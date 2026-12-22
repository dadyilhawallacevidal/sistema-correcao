using System.Globalization;
using System.Text.RegularExpressions;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Leitura.Domain;

/// <summary>Motivos de alerta (contrato, 4.3) e o tipo de cada um.</summary>
public static class MotivosDeAlerta
{
    public const string NaoDecodificado = "naoDecodificado";
    public const string FormatoInvalido = "formatoInvalido";
    public const string SimuladoDesconhecido = "simuladoDesconhecido";
    public const string MatriculaInexistente = "matriculaInexistente";
    public const string TemplateDesconhecido = "templateDesconhecido";
    public const string DiferenteDaProva = "diferenteDaProva";
    public const string TipoNaoSuportado = "tipoNaoSuportado";
    public const string SimuladoDiferenteDoLote = "simuladoDiferenteDoLote";
    public const string SimuladoForaDeAplicacao = "simuladoForaDeAplicacao";
    public const string CartaoJaRecebido = "cartaoJaRecebido";

    public static TipoAlerta TipoDe(string motivo) => motivo switch
    {
        NaoDecodificado or FormatoInvalido or SimuladoDesconhecido => TipoAlerta.QrIlegivel,
        MatriculaInexistente => TipoAlerta.AlunoDesconhecido,
        CartaoJaRecebido => TipoAlerta.Duplicado,
        TemplateDesconhecido or DiferenteDaProva or TipoNaoSuportado or SimuladoDiferenteDoLote or SimuladoForaDeAplicacao
            => TipoAlerta.TemplateIncompativel,
        _ => throw new ArgumentOutOfRangeException(nameof(motivo), motivo, "Motivo de alerta desconhecido."),
    };

    /// <summary>Cartão que só resta descartar (contrato, item 62).</summary>
    public static bool SoDescarte(string motivo) => motivo is DiferenteDaProva or TipoNaoSuportado;
}

/// <summary>Conteúdo do QR (contrato, 4.1): <c>1;{template};{unidade};{turma};{simulado};{matricula}</c>.</summary>
public sealed partial record QrDoCartao(int Template, int Unidade, int Turma, int Simulado, string Matricula)
{
    [GeneratedRegex(@"\A[A-Za-z0-9./-]{1,20}\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex Matriculas();

    /// <summary>Nulo quando o texto não é um QR de cartão por aluno.</summary>
    public static QrDoCartao? Interpretar(string? conteudo)
    {
        if (conteudo is null || conteudo.Length > Cartao.QrMaximo)
        {
            return null;
        }

        var campos = conteudo.Split(';');
        if (campos.Length != 6 || campos[0] != "1" || !Matriculas().IsMatch(campos[5]))
        {
            return null;
        }

        Span<int> numeros = stackalloc int[4];
        for (var i = 0; i < numeros.Length; i++)
        {
            if (!int.TryParse(campos[i + 1], NumberStyles.None, CultureInfo.InvariantCulture, out numeros[i])
                || numeros[i] <= 0)
            {
                return null;
            }
        }

        return new QrDoCartao(numeros[0], numeros[1], numeros[2], numeros[3], campos[5]);
    }
}

public sealed record MarcaDaQuestao(char Letra, bool Marcada, bool Duvidosa, bool Rasura);

/// <summary>Regras que ligam a leitura do motor à resposta e à situação do cartão (contrato, 2.2 e 5.1).</summary>
public static class RegrasDeLeitura
{
    /// <summary>Resposta efetiva vinda do motor; duvidosa fica pendente.</summary>
    public static (TipoResposta Resposta, char? Letra) DoMotor(
        ClassificacaoLida classificacao, IEnumerable<MarcaDaQuestao> marcas)
        => classificacao switch
        {
            ClassificacaoLida.Unica => (TipoResposta.Letra, marcas.First(m => m.Marcada).Letra),
            ClassificacaoLida.Branco => (TipoResposta.Branco, null),
            ClassificacaoLida.Multipla => (TipoResposta.Multipla, null),
            _ => (TipoResposta.Pendente, null),
        };

    /// <summary>O que <c>Aceitar</c> aplica: as marcadas ou duvidosas, sem rasura.</summary>
    public static (TipoResposta Resposta, char? Letra) Sugestao(IEnumerable<MarcaDaQuestao> marcas)
    {
        var lidas = marcas.Where(m => (m.Marcada || m.Duvidosa) && !m.Rasura).Take(2).ToList();
        return lidas.Count switch
        {
            0 => (TipoResposta.Branco, null),
            1 => (TipoResposta.Letra, lidas[0].Letra),
            _ => (TipoResposta.Multipla, null),
        };
    }

    /// <summary>Todas as flags do quadro marcadas ao mesmo tempo (RN-09).</summary>
    public static bool FlagsContraditorias(IReadOnlyCollection<bool> marcadas) => marcadas.Count > 1 && marcadas.All(m => m);

    /// <summary>
    /// Estado do cartão identificado e válido ao fim da leitura. Pendência sempre vai para revisão;
    /// cartão já confirmado não volta à fila só por avisos do motor.
    /// </summary>
    public static EstadoCartao EstadoAposLeitura(bool temPendencia, bool requerRevisao, bool confirmado)
    {
        if (temPendencia)
        {
            return EstadoCartao.RequerRevisao;
        }

        if (confirmado)
        {
            return EstadoCartao.Revisado;
        }

        return requerRevisao ? EstadoCartao.RequerRevisao : EstadoCartao.Lido;
    }

    /// <summary>Estado exibido do lote (contrato, 2.3).</summary>
    public static EstadoLote EstadoDoLote(
        FaseLote fase, IReadOnlyDictionary<EstadoCartao, int> contadores, int totalPaginas = 0)
    {
        bool Tem(params EstadoCartao[] estados) => estados.Any(e => contadores.GetValueOrDefault(e) > 0);

        return fase switch
        {
            FaseLote.Recebido => EstadoLote.Recebido,
            FaseLote.Dividindo => EstadoLote.Dividindo,
            FaseLote.Falhou => EstadoLote.Falhou,
            _ when Tem(EstadoCartao.Recebido, EstadoCartao.Processando) => EstadoLote.Lendo,
            // Página que não virou cartão é pendência, ainda que os cartões que existem estejam certos.
            _ when contadores.Values.Sum() < totalPaginas => EstadoLote.ConcluidoComPendencias,
            _ when Tem(
                EstadoCartao.RequerRevisao, EstadoCartao.NaoIdentificado, EstadoCartao.Duplicado, EstadoCartao.Erro)
                => EstadoLote.ConcluidoComPendencias,
            _ => EstadoLote.Concluido,
        };
    }
}
