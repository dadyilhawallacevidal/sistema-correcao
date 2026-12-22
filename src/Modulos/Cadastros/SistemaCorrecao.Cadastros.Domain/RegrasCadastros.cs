using System.Text.RegularExpressions;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Cadastros.Domain;

/// <summary>Regras de campo dos cadastros (contrato do piloto, 1.1). Validadores e importação usam as mesmas.</summary>
public static partial class RegrasCadastros
{
    public const int AnoLetivoMinimo = 2000;
    public const int AnoLetivoMaximo = 2100;
    public const int SerieMaximo = 40;
    public const int NomeDaTurmaMaximo = 30;
    public const int MatriculaMaximo = 20;
    public const int NomeDeAlunoMinimo = 3;
    public const int NomeDeAlunoMaximo = 150;

    public const string MensagemAnoLetivo = "O ano letivo vai de 2000 a 2100.";
    public const string MensagemSerie = "A série tem de 1 a 40 caracteres.";
    public const string MensagemNomeDaTurma = "O nome tem de 1 a 30 caracteres.";
    public const string MensagemMatricula = "Use até 20 letras, números, ponto, barra ou hífen.";
    public const string MensagemNomeDeAluno = "O nome deve ter entre 3 e 150 caracteres.";
    public const string MensagemDataNascimento = "Informe uma data entre 1900 e hoje.";

    private static readonly DateOnly NascimentoMinimo = new(1900, 1, 1);

    /// <summary>Sem <c>;</c>: a matrícula vai no QR.</summary>
    [GeneratedRegex(@"\A[A-Za-z0-9./-]+\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex FormatoDaMatricula();

    public static bool AnoLetivoValido(int? ano) => ano is >= AnoLetivoMinimo and <= AnoLetivoMaximo;

    public static bool SerieValida(string? serie) => Tamanho(serie, 1, SerieMaximo);

    public static bool NomeDaTurmaValido(string? nome) => Tamanho(nome, 1, NomeDaTurmaMaximo);

    public static bool MatriculaValida(string? matricula)
        => matricula is { Length: > 0 and <= MatriculaMaximo } && FormatoDaMatricula().IsMatch(matricula);

    public static bool NomeDeAlunoValido(string? nome) => Tamanho(nome, NomeDeAlunoMinimo, NomeDeAlunoMaximo);

    public static bool DataNascimentoValida(DateOnly data, DateOnly hoje) => data >= NascimentoMinimo && data <= hoje;

    internal static string Exigir(string? valor, Func<string?, bool> regra, string campo, string mensagem)
    {
        var texto = valor?.Trim();
        return regra(texto) ? texto! : throw Erro.Validacao(campo, mensagem);
    }

    private static bool Tamanho(string? texto, int minimo, int maximo)
        => texto?.Trim().Length is { } tamanho && tamanho >= minimo && tamanho <= maximo;
}
