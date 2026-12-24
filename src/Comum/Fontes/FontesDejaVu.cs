using System.Collections.Concurrent;
using SkiaSharp;

namespace SistemaCorrecao.Comum.Fontes;

/// <summary>
/// Fontes dos documentos e do cartão desenhado: as seis famílias livres da imagem Docker (ou da distribuição), em
/// quatro variantes cada, sem negrito nem itálico sintéticos. Código comum incluído por link nos projetos que desenham
/// com SkiaSharp ou servem os arquivos (cada um compila a própria cópia).
/// </summary>
internal static class FontesDejaVu
{
    public const string FamiliaPadrao = "DejaVu Sans";

    // Os pacotes usam "Oblique" nas DejaVu sem serifa e "Italic" nas demais; as Liberation chamam o normal de Regular.
    private static readonly Dictionary<string, (string Base, string Regular, string Italico)> Variantes = new(StringComparer.Ordinal)
    {
        ["DejaVu Sans"] = ("DejaVuSans", "", "Oblique"),
        ["DejaVu Serif"] = ("DejaVuSerif", "", "Italic"),
        ["DejaVu Sans Mono"] = ("DejaVuSansMono", "", "Oblique"),
        ["Liberation Sans"] = ("LiberationSans", "Regular", "Italic"),
        ["Liberation Serif"] = ("LiberationSerif", "Regular", "Italic"),
        ["Liberation Mono"] = ("LiberationMono", "Regular", "Italic"),
    };

    private static readonly string[] Pastas =
    [
        "/usr/share/fonts/truetype/dejavu",
        "/usr/share/fonts/truetype/liberation",
        "/usr/share/fonts/truetype/liberation2",
        "/usr/share/fonts/dejavu-sans-fonts",
        "/usr/share/fonts/dejavu-serif-fonts",
        "/usr/share/fonts/dejavu-sans-mono-fonts",
        "/usr/share/fonts/liberation-sans-fonts",
        "/usr/share/fonts/liberation-serif-fonts",
        "/usr/share/fonts/liberation-mono-fonts",
        "/usr/share/fonts/dejavu",
        "/usr/share/fonts/TTF",
        Environment.GetFolderPath(Environment.SpecialFolder.Fonts),
    ];

    private static readonly ConcurrentDictionary<string, Lazy<SKTypeface>> Carregadas = new(StringComparer.Ordinal);

    /// <summary>A lista fechada de famílias, na ordem do editor.</summary>
    public static IReadOnlyList<string> Familias { get; } = [.. Variantes.Keys];

    /// <summary>Os 24 nomes de arquivo; nada fora daqui é lido nem servido.</summary>
    public static IReadOnlyList<string> Arquivos { get; } =
    [
        .. from familia in Familias
           from negrito in new[] { false, true }
           from italico in new[] { false, true }
           select NomeDoArquivo(familia, negrito, italico),
    ];

    public static SKTypeface Obter(bool negrito) => Obter(FamiliaPadrao, negrito, italico: false);

    public static SKTypeface Obter(string familia, bool negrito, bool italico)
    {
        var arquivo = NomeDoArquivo(familia, negrito, italico);
        return Carregadas.GetOrAdd(arquivo, nome => new Lazy<SKTypeface>(() => SKTypeface.FromFile(Caminho(nome)))).Value;
    }

    public static string NomeDoArquivo(string familia, bool negrito, bool italico)
    {
        if (!Variantes.TryGetValue(familia, out var v))
        {
            throw new ArgumentException($"Família de fonte desconhecida: {familia}.", nameof(familia));
        }

        var estilo = (negrito, italico) switch
        {
            (false, false) => v.Regular,
            (true, false) => "Bold",
            (false, true) => v.Italico,
            (true, true) => "Bold" + v.Italico,
        };
        return estilo.Length == 0 ? $"{v.Base}.ttf" : $"{v.Base}-{estilo}.ttf";
    }

    /// <summary>Caminho do arquivo no sistema; nulo quando ele não está instalado ou o nome não é da lista.</summary>
    public static string? Localizar(string arquivo)
        => Arquivos.Contains(arquivo, StringComparer.Ordinal)
            ? Pastas.Where(p => p.Length > 0).Select(p => Path.Combine(p, arquivo)).FirstOrDefault(File.Exists)
            : null;

    public static string Caminho(string arquivo)
    {
        if (!Arquivos.Contains(arquivo, StringComparer.Ordinal))
        {
            throw new ArgumentException($"Fonte fora da lista: {arquivo}.", nameof(arquivo));
        }

        return Localizar(arquivo)
            ?? throw new FileNotFoundException($"Fonte {arquivo} não encontrada (instale as fontes DejaVu e Liberation).");
    }
}
