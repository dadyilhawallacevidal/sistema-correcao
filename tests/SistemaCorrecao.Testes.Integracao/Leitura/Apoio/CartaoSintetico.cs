using System.Globalization;
using System.IO.Compression;
using System.Text;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using OpenCvSharp;
using ZXing.QrCode.Internal;

namespace SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

/// <param name="Qr">Conteúdo do QR; nulo = página sem QR.</param>
/// <param name="Marcas">Questão → letras pintadas por inteiro.</param>
/// <param name="Meias">Questão → letra pintada pela metade (duvidosa).</param>
/// <param name="Flags">Campos do quadro pintados.</param>
public sealed record Pagina(
    string? Qr,
    IReadOnlyDictionary<int, string>? Marcas = null,
    IReadOnlyDictionary<int, char>? Meias = null,
    IReadOnlyList<string>? Flags = null);

/// <summary>Cartões desenhados sobre a referência embutida no motor; nenhum dado real.</summary>
public static class CartaoSintetico
{
    public const string ChaveDoLayout = "teste/32";

    /// <summary>A4 a 200 dpi.</summary>
    private const int Largura = 1654;

    private const int Altura = 2339;

    public static readonly TemplateLayout Layout = EmbeddedLayoutRepository.Padrao.Carregar("semed-manaus/32");

    public static byte[] Png(Pagina pagina)
    {
        using var referencia = Cv2.ImDecode(Layout.ReferenciaPng!, ImreadModes.Grayscale);
        using var imagem = new Mat();
        Cv2.Resize(referencia, imagem, new Size(Largura, Altura), 0, 0, InterpolationFlags.Cubic);
        var escala = (double)Largura / Layout.LarguraMaster;

        Point Centro(BolhaLayout b) => new((int)Math.Round(b.X * escala), (int)Math.Round(b.Y * escala));
        var raio = (int)Math.Round(Layout.RaioBolha * escala);
        BolhaLayout Bolha(int numero, char letra)
            => Layout.Questoes.Single(q => q.Numero == numero).Alternativas.Single(b => b.Letra == letra);

        foreach (var (numero, letras) in pagina.Marcas ?? new Dictionary<int, string>())
        {
            foreach (var letra in letras)
            {
                Cv2.Circle(imagem, Centro(Bolha(numero, letra)), raio, Scalar.All(0), -1);
            }
        }

        foreach (var (numero, letra) in pagina.Meias ?? new Dictionary<int, char>())
        {
            Cv2.Ellipse(imagem, Centro(Bolha(numero, letra)), new Size(raio, raio), 0, 90, 270, Scalar.All(0), -1);
        }

        foreach (var flag in pagina.Flags ?? [])
        {
            Cv2.Circle(imagem, Centro(Layout.Flags[flag]), raio, Scalar.All(0), -1);
        }

        if (pagina.Qr is { } conteudo)
        {
            DesenharQr(
                imagem, conteudo, (int)((Layout.Qr.X + 20) * escala), (int)((Layout.Qr.Y + 20) * escala),
                (int)((Layout.Qr.Largura - 40) * escala));
        }

        Cv2.ImEncode(".png", imagem, out var png);
        return png;
    }

    public static byte[] Pdf(params Pagina[] paginas) => CriarPdf([.. paginas.Select(Png)]);

    private static void DesenharQr(Mat imagem, string conteudo, int x, int y, int lado)
    {
        var matriz = ZXing.QrCode.Internal.Encoder.encode(conteudo, ErrorCorrectionLevel.H).Matrix;
        const int silencio = 4;
        var modulo = lado / (matriz.Width + (2 * silencio));
        var total = (matriz.Width + (2 * silencio)) * modulo;
        Cv2.Rectangle(imagem, new Rect(x, y, total, total), Scalar.All(255), -1);
        for (var i = 0; i < matriz.Width; i++)
        {
            for (var j = 0; j < matriz.Height; j++)
            {
                if (matriz[i, j] == 1)
                {
                    Cv2.Rectangle(
                        imagem,
                        new Rect(x + ((i + silencio) * modulo), y + ((j + silencio) * modulo), modulo, modulo),
                        Scalar.All(0),
                        -1);
                }
            }
        }
    }

    /// <summary>PDF mínimo, uma imagem em cinza por página, dimensionada para voltar ao mesmo tamanho a 200 dpi.</summary>
    private static byte[] CriarPdf(IReadOnlyList<byte[]> imagens)
    {
        using var saida = new MemoryStream();
        var posicoes = new List<long>();

        void Escrever(string texto) => saida.Write(Encoding.Latin1.GetBytes(texto));

        void Objeto(int numero)
        {
            posicoes.Add(saida.Position);
            Escrever($"{numero} 0 obj\n");
        }

        Escrever("%PDF-1.4\n");
        Objeto(1);
        Escrever("<< /Type /Catalog /Pages 2 0 R >>\nendobj\n");
        Objeto(2);
        var filhas = string.Join(" ", Enumerable.Range(0, imagens.Count).Select(i => $"{3 + (i * 3)} 0 R"));
        Escrever($"<< /Type /Pages /Count {imagens.Count} /Kids [{filhas}] >>\nendobj\n");

        for (var i = 0; i < imagens.Count; i++)
        {
            using var cinza = Cv2.ImDecode(imagens[i], ImreadModes.Grayscale);
            cinza.GetArray(out byte[] pixels);
            var largura = (cinza.Width * 72.0 / 200).ToString("0.####", CultureInfo.InvariantCulture);
            var altura = (cinza.Height * 72.0 / 200).ToString("0.####", CultureInfo.InvariantCulture);
            var pagina = 3 + (i * 3);

            Objeto(pagina);
            Escrever($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {largura} {altura}] "
                + $"/Resources << /XObject << /Im0 {pagina + 2} 0 R >> >> /Contents {pagina + 1} 0 R >>\nendobj\n");
            var conteudo = $"q {largura} 0 0 {altura} 0 0 cm /Im0 Do Q";
            Objeto(pagina + 1);
            Escrever($"<< /Length {conteudo.Length} >>\nstream\n{conteudo}\nendstream\nendobj\n");

            using var comprimido = new MemoryStream();
            using (var zlib = new ZLibStream(comprimido, CompressionLevel.Fastest, leaveOpen: true))
            {
                zlib.Write(pixels);
            }

            Objeto(pagina + 2);
            Escrever($"<< /Type /XObject /Subtype /Image /Width {cinza.Width} /Height {cinza.Height} /ColorSpace /DeviceGray "
                + $"/BitsPerComponent 8 /Filter /FlateDecode /Length {comprimido.Length} >>\nstream\n");
            saida.Write(comprimido.ToArray());
            Escrever("\nendstream\nendobj\n");
        }

        var xref = saida.Position;
        Escrever($"xref\n0 {posicoes.Count + 1}\n0000000000 65535 f \n");
        foreach (var posicao in posicoes)
        {
            Escrever($"{posicao:D10} 00000 n \n");
        }

        Escrever($"trailer\n<< /Size {posicoes.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return saida.ToArray();
    }
}
