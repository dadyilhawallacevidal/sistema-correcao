using System.Globalization;
using System.Text.RegularExpressions;
using SistemaCorrecao.Compartilhado.Validacao;

namespace SistemaCorrecao.Tenancy.Domain;

public static partial class Cor
{
    public const double ContrasteMinimo = 4.5;

    [GeneratedRegex(@"\A#[0-9A-Fa-f]{6}\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex Formato();

    public static bool EhValida(string cor) => Formato().IsMatch(cor);

    public static string Normalizar(string cor) => cor.ToUpperInvariant();

    /// <summary>Razão de contraste WCAG 2.1 entre a cor (#RRGGBB válida) e o branco.</summary>
    public static double ContrasteComBranco(string cor)
    {
        var luminancia = 0.2126 * Canal(cor, 1) + 0.7152 * Canal(cor, 3) + 0.0722 * Canal(cor, 5);
        return 1.05 / (luminancia + 0.05);
    }

    public static bool ServeComoPrimaria(string cor) => ContrasteComBranco(cor) >= ContrasteMinimo;

    private static double Canal(string cor, int inicio)
    {
        var valor = int.Parse(cor.AsSpan(inicio, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) / 255.0;
        return valor <= 0.04045 ? valor / 12.92 : Math.Pow((valor + 0.055) / 1.055, 2.4);
    }
}

/// <summary>Cores de marca; nulo significa "herdar".</summary>
public sealed record Tema(string? CorPrimaria, string? CorSecundaria)
{
    public const string PrimariaPadrao = "#1F3B5A";
    public const string SecundariaPadrao = "#F28C28";

    public static Tema Vazio { get; } = new(null, null);

    /// <summary>Cliente sobre empresa sobre padrão da plataforma, cor a cor.</summary>
    public static Tema Efetivo(Tema? cliente, Tema? empresa) => new(
        cliente?.CorPrimaria ?? empresa?.CorPrimaria ?? PrimariaPadrao,
        cliente?.CorSecundaria ?? empresa?.CorSecundaria ?? SecundariaPadrao);
}
