using System.Globalization;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Services;

/// <summary>Regras de correção (contrato, seção 5). Puro: mesma entrada, mesma saída.</summary>
public static class CorretorDeCartao
{
    public const string MotivoGabaritoDivergente = "gabaritoDivergente";
    public const string MotivoGabaritoIncompleto = "gabaritoIncompleto";
    public const string MotivoErroDeLeitura = "erroDeLeitura";

    private const decimal NotaSemPesos = 10m;

    /// <param name="prova">Gabarito, pesos e anulações atuais.</param>
    /// <param name="cartao">Cartão que vale para o aluno, com as respostas e flags efetivas.</param>
    /// <param name="versaoTxt">Versão do template; define as flags que impedem a correção. Vazia = 1.2.</param>
    public static Correcao Corrigir(ProvaRef prova, CartaoValido cartao, string? versaoTxt)
    {
        ArgumentNullException.ThrowIfNull(prova);
        ArgumentNullException.ThrowIfNull(cartao);

        if (cartao.Estado == EstadoCartao.Erro)
        {
            return Correcao.SemNota(SituacaoResultado.Erro, MotivoErroDeLeitura);
        }

        // Em leitura ou em revisão: as flags e respostas ainda podem mudar.
        if (cartao.Estado is not (EstadoCartao.Lido or EstadoCartao.Revisado))
        {
            return Correcao.SemNota(SituacaoResultado.Pendente, null);
        }

        var impedem = FlagsQueImpedem(versaoTxt);
        var flags = impedem
            .Select(nome => (Nome: nome, Lidas: cartao.Flags.Where(f => string.Equals(f.Nome, nome, StringComparison.OrdinalIgnoreCase))))
            .ToList();
        var marcadas = flags.Where(f => f.Lidas.Any(l => l.Marcada == true)).Select(f => f.Nome).ToList();
        if (marcadas.Count > 0)
        {
            return Correcao.SemNota(SituacaoResultado.NaoCorrigido, string.Join(", ", marcadas));
        }

        if (flags.Any(f => f.Lidas.Any(l => l.Marcada is null)))
        {
            return Correcao.SemNota(SituacaoResultado.Pendente, null);
        }

        var questoes = prova.Questoes.OrderBy(q => q.Numero).ToList();
        var respostas = cartao.Respostas.OrderBy(r => r.Numero).ToList();
        if (questoes.Count == 0 || !questoes.Select(q => q.Numero).SequenceEqual(respostas.Select(r => r.Numero)))
        {
            return Correcao.SemNota(SituacaoResultado.Erro, MotivoGabaritoDivergente);
        }

        if (questoes.Any(q => !q.Anulada && q.Gabarito is null))
        {
            return Correcao.SemNota(SituacaoResultado.Erro, MotivoGabaritoIncompleto);
        }

        if (respostas.Any(r => r.Resposta == TipoResposta.Pendente))
        {
            return Correcao.SemNota(SituacaoResultado.Pendente, null);
        }

        return Calcular(questoes, respostas);
    }

    /// <summary>Soma dos pesos; sem pesos, 10.</summary>
    public static decimal NotaMaxima(ProvaRef prova)
        => TemPesos(prova.Questoes) ? Arredondar(prova.Questoes.Sum(q => q.Peso ?? 0)) : NotaSemPesos;

    /// <summary>Impressão do que entra na nota: número, gabarito, disciplina, assunto, peso e anulação.</summary>
    public static string VersaoDoGabarito(ProvaRef prova)
        => TextoHelper.Sha256Hex(string.Join('\n', prova.Questoes.OrderBy(q => q.Numero).Select(q => string.Join(
            '\u001f',
            q.Numero.ToString(CultureInfo.InvariantCulture),
            q.Gabarito?.ToString(),
            q.Disciplina,
            q.Assunto,
            // G29 tira os zeros à direita: 2 e 2,000 são o mesmo peso.
            q.Peso?.ToString("G29", CultureInfo.InvariantCulture),
            q.Anulada ? "1" : "0"))));

    /// <summary>Flags do quadro do aplicador que deixam o cartão sem correção (RN-08; contrato, 5.3).</summary>
    public static IReadOnlyList<string> FlagsQueImpedem(string? versaoTxt) => versaoTxt switch
    {
        "1.0" or "1.1" => ["ausente", "presenteNaoRespondeu"],
        "1.4" => ["ausente", "laudadoNaoRealizou", "transferido"],
        _ => ["ausente", "deficiente", "abandono", "transferido"],
    };

    private static Correcao Calcular(IReadOnlyList<QuestaoRef> questoes, IReadOnlyList<RespostaRef> respostas)
    {
        var comPesos = TemPesos(questoes);
        decimal Valor(QuestaoRef q) => comPesos ? q.Peso ?? 0 : 1;

        var corrigidas = questoes.Zip(respostas, (questao, resposta) =>
        {
            var classe = Classificar(questao, resposta);
            return new QuestaoCorrigida(
                questao.Numero,
                questao.Disciplina,
                questao.Assunto,
                resposta.Resposta,
                resposta.Resposta == TipoResposta.Letra ? resposta.Letra : null,
                questao.Gabarito,
                questao.Peso,
                classe,
                classe is ClasseQuestao.Acerto or ClasseQuestao.Anulada ? Valor(questao) : 0,
                // A porta de leitura ainda não informa a origem de cada resposta.
                Revisada: false);
        }).ToList();

        var acertos = corrigidas.Count(q => q.Classe == ClasseQuestao.Acerto);
        var anuladas = corrigidas.Count(q => q.Classe == ClasseQuestao.Anulada);
        // Arredonda uma vez só, no fim (RN-05).
        var nota = comPesos
            ? Arredondar(corrigidas.Sum(q => q.Pontos))
            : Arredondar(NotaSemPesos * (acertos + anuladas) / corrigidas.Count);

        var disciplinas = corrigidas
            .Zip(questoes, (corrigida, questao) => (Corrigida: corrigida, Possivel: Valor(questao)))
            .GroupBy(x => x.Corrigida.Disciplina)
            .Select(grupo =>
            {
                var pontos = grupo.Sum(x => x.Corrigida.Pontos);
                var possiveis = grupo.Sum(x => x.Possivel);
                return new DisciplinaCorrigida(
                    grupo.Key,
                    grupo.Count(x => x.Corrigida.Classe == ClasseQuestao.Acerto),
                    grupo.Count(x => x.Corrigida.Classe == ClasseQuestao.Erro),
                    grupo.Count(x => x.Corrigida.Classe == ClasseQuestao.Branco),
                    grupo.Count(x => x.Corrigida.Classe == ClasseQuestao.Rasura),
                    grupo.Count(x => x.Corrigida.Classe == ClasseQuestao.Anulada),
                    pontos,
                    possiveis,
                    possiveis == 0 ? 0 : Arredondar(NotaSemPesos * pontos / possiveis));
            })
            .ToList();

        return new Correcao(
            SituacaoResultado.Corrigido,
            null,
            nota,
            comPesos ? Arredondar(questoes.Sum(Valor)) : NotaSemPesos,
            acertos,
            corrigidas.Count(q => q.Classe == ClasseQuestao.Erro),
            corrigidas.Count(q => q.Classe == ClasseQuestao.Branco),
            corrigidas.Count(q => q.Classe == ClasseQuestao.Rasura),
            anuladas,
            corrigidas,
            disciplinas);
    }

    /// <summary>Precedência: anulada, acerto, branco, rasura, erro (RN-04).</summary>
    private static ClasseQuestao Classificar(QuestaoRef questao, RespostaRef resposta) => resposta.Resposta switch
    {
        _ when questao.Anulada => ClasseQuestao.Anulada,
        TipoResposta.Letra when resposta.Letra == questao.Gabarito => ClasseQuestao.Acerto,
        TipoResposta.Branco => ClasseQuestao.Branco,
        TipoResposta.Multipla => ClasseQuestao.Rasura,
        _ => ClasseQuestao.Erro,
    };

    private static bool TemPesos(IReadOnlyList<QuestaoRef> questoes) => questoes.Any(q => q.Peso is not null);

    private static decimal Arredondar(decimal valor) => Math.Round(valor, 2, MidpointRounding.AwayFromZero);
}
