using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Testes.Unidade.Resultados;

/// <summary>Atalhos para montar provas e cartões fictícios.</summary>
internal static class Provas
{
    /// <summary>Uma questão por letra; <c>peso</c> igual para todas, ou nenhuma.</summary>
    public static ProvaRef De(string gabarito, decimal? peso = null, params int[] anuladas)
        => Com([.. gabarito.Select((letra, i) => Questao(i + 1, letra, "Matemática", peso, anuladas.Contains(i + 1)))]);

    public static QuestaoRef Questao(
        int numero, char? gabarito, string disciplina, decimal? peso = null, bool anulada = false, string? assunto = null)
        => new(numero, gabarito, disciplina, assunto, peso, anulada);

    public static ProvaRef Com(params QuestaoRef[] questoes)
        => new(SimuladoId: 1, TemplateId: 2, questoes.Length, QtdAlternativas: 5, LayoutId: 3, questoes);

    /// <summary>
    /// Uma posição por questão: letra, <c>-</c> branco, <c>*</c> múltipla, <c>?</c> pendente. Flags marcadas em
    /// <paramref name="marcadas"/> e pendentes em <paramref name="pendentes"/>.
    /// </summary>
    public static CartaoValido Cartao(
        string respostas,
        EstadoCartao estado = EstadoCartao.Lido,
        string[]? marcadas = null,
        string[]? pendentes = null,
        long alunoId = 10,
        long id = 100)
        => new(
            id,
            Guid.Parse($"00000000-0000-7000-8000-{id:000000000000}"),
            alunoId,
            estado,
            [.. respostas.Select((c, i) => Resposta(i + 1, c))],
            [
                .. (marcadas ?? []).Select(n => new FlagRef(n, true)),
                .. (pendentes ?? []).Select(n => new FlagRef(n, null)),
                new FlagRef("outra", false),
            ]);

    public static RespostaRef Resposta(int numero, char marca) => marca switch
    {
        '-' => new(numero, TipoResposta.Branco, null),
        '*' => new(numero, TipoResposta.Multipla, null),
        '?' => new(numero, TipoResposta.Pendente, null),
        _ => new(numero, TipoResposta.Letra, marca),
    };
}
