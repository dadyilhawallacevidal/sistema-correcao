using PdfSharp.Fonts;

namespace SistemaCorrecao.Avaliacoes.Infra.Documentos;

/// <summary>PDFsharp no Linux não acha fontes sozinho: usa as DejaVu da imagem Docker (ou da distribuição).</summary>
internal sealed class FontesDejaVu : IFontResolver
{
    public const string Familia = "DejaVu Sans";

    private const string Normal = "DejaVuSans";
    private const string Negrito = "DejaVuSans-Bold";

    private static readonly string[] Pastas =
    [
        "/usr/share/fonts/truetype/dejavu",
        "/usr/share/fonts/dejavu-sans-fonts",
        "/usr/share/fonts/dejavu",
        "/usr/share/fonts/TTF",
        Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
    ];

    private static readonly Lock Trava = new();

    /// <summary>A configuração do PDFsharp é global: quem chegar primeiro define o resolvedor.</summary>
    public static void Registrar()
    {
        lock (Trava)
        {
            GlobalFontSettings.FontResolver ??= new FontesDejaVu();
        }
    }

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        => string.Equals(familyName, Familia, StringComparison.OrdinalIgnoreCase)
            ? new FontResolverInfo(isBold ? Negrito : Normal, false, isItalic)
            : null;

    public byte[]? GetFont(string faceName)
    {
        var arquivo = Pastas
            .Where(p => p.Length > 0)
            .Select(p => Path.Combine(p, faceName + ".ttf"))
            .FirstOrDefault(File.Exists);
        return arquivo is null
            ? throw new FileNotFoundException($"Fonte {faceName} não encontrada (instale as fontes DejaVu).")
            : File.ReadAllBytes(arquivo);
    }
}
