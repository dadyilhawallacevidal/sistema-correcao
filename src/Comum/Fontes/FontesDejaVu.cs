using SkiaSharp;

namespace SistemaCorrecao.Comum.Fontes;

/// <summary>
/// Fontes dos documentos e do cartão desenhado: as DejaVu da imagem Docker (ou da distribuição). Código comum incluído
/// por link nos projetos <c>Infra</c> que desenham com SkiaSharp (cada um compila a própria cópia).
/// </summary>
internal static class FontesDejaVu
{
    private static readonly string[] Pastas =
    [
        "/usr/share/fonts/truetype/dejavu",
        "/usr/share/fonts/dejavu-sans-fonts",
        "/usr/share/fonts/dejavu",
        "/usr/share/fonts/TTF",
        Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
    ];

    private static readonly Lazy<SKTypeface> Normal = new(() => Carregar("DejaVuSans"));
    private static readonly Lazy<SKTypeface> Negrito = new(() => Carregar("DejaVuSans-Bold"));

    public static SKTypeface Obter(bool negrito) => negrito ? Negrito.Value : Normal.Value;

    private static SKTypeface Carregar(string nome)
    {
        var arquivo = Pastas
            .Where(p => p.Length > 0)
            .Select(p => Path.Combine(p, nome + ".ttf"))
            .FirstOrDefault(File.Exists);
        return arquivo is null
            ? throw new FileNotFoundException($"Fonte {nome} não encontrada (instale as fontes DejaVu).")
            : SKTypeface.FromFile(arquivo);
    }
}
