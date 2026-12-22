using System.Text.RegularExpressions;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Tenancy.Domain;

/// <summary>Formatos dos campos de tenancy (contrato, seção 3).</summary>
public static partial class RegrasTenancy
{
    public const int NomeMinimo = 3;
    public const int NomeMaximo = 150;
    public const int SlugMinimo = 3;
    public const int SlugMaximo = 50;
    public const int DominioMaximo = 253;
    public const int EmailMaximo = 254;
    public const int DistritoMaximo = 100;

    [GeneratedRegex(@"\A[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex Slug();

    [GeneratedRegex(@"\A(?=.{1,253}\z)[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?(\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)*\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex Hostname();

    [GeneratedRegex(@"\A[0-9]{8}\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex Inep();

    public static bool NomeValido(string? nome) => nome?.Trim().Length is >= NomeMinimo and <= NomeMaximo;

    public static bool SlugValido(string? slug)
        => slug is { Length: >= SlugMinimo and <= SlugMaximo } && Slug().IsMatch(slug);

    public static bool DominioValido(string dominio) => Hostname().IsMatch(dominio);

    public static bool InepValido(string inep) => Inep().IsMatch(inep);

    internal static string ExigirNome(string nome) => NomeValido(nome)
        ? nome.Trim()
        : throw Erro.Validacao("nome", $"O nome deve ter entre {NomeMinimo} e {NomeMaximo} caracteres.");

    internal static string ExigirSlug(string slug) => SlugValido(slug)
        ? slug
        : throw Erro.Validacao("slug", "O slug deve ter de 3 a 50 letras minúsculas, números e hífens.");

    internal static string? ExigirDominio(string? dominio)
    {
        var normalizado = TextoHelper.OpcionalMinusculo(dominio);
        return normalizado is null || DominioValido(normalizado)
            ? normalizado
            : throw Erro.Validacao("dominio", "Informe um domínio válido, sem protocolo e sem caminho.");
    }

    internal static Tema ExigirTema(Tema tema)
    {
        var primaria = ExigirCor(tema.CorPrimaria, "tema.corPrimaria");
        if (primaria is not null && !Cor.ServeComoPrimaria(primaria))
        {
            throw Erro.Validacao("tema.corPrimaria", "Contraste com texto branco abaixo de 4,5:1.");
        }

        return new Tema(primaria, ExigirCor(tema.CorSecundaria, "tema.corSecundaria"));
    }

    private static string? ExigirCor(string? cor, string campo)
    {
        var texto = TextoHelper.Opcional(cor);
        if (texto is null)
        {
            return null;
        }

        return Cor.EhValida(texto) ? Cor.Normalizar(texto) : throw Erro.Validacao(campo, "Use o formato #RRGGBB.");
    }
}
