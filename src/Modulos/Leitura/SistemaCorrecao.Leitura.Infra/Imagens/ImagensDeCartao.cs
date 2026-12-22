using System.Drawing;
using OmrEngine.Contracts;
using OpenCvSharp;
using PDFtoImage;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Contracts;
using SkiaSharp;

namespace SistemaCorrecao.Leitura.Infra.Imagens;

/// <summary>PDFium para as páginas, OpenCV para os recortes e o ZXing do motor para o QR.</summary>
internal sealed class ImagensDeCartao(IQrDecoder qr) : IImagensDeCartao
{
    private static readonly RenderOptions Renderizacao = new(Dpi: 200, Grayscale: true);

    public DocumentoPdf? Inspecionar(Stream pdf)
    {
        try
        {
            var paginas = Conversion.GetPageCount(pdf, leaveOpen: true);
            pdf.Position = 0;
            IList<SizeF> tamanhos = Conversion.GetPageSizes(pdf, leaveOpen: true);
            return new DocumentoPdf(paginas, tamanhos.Max(t => (double)Math.Max(t.Width, t.Height)));
        }
        catch (Exception erro) when (erro is not OutOfMemoryException)
        {
            return null;
        }
    }

    public IEnumerable<byte[]?> Paginas(byte[] pdf)
    {
        using var origem = new MemoryStream(pdf, writable: false);
        var total = Abrir(() => Conversion.GetPageCount(origem, leaveOpen: true));
        var proxima = 0;
        while (proxima < total)
        {
            origem.Position = 0;
            var aPartirDaProxima = new System.Range(proxima, Index.End);
            using var imagens = Conversion
                .ToImages(origem, aPartirDaProxima, leaveOpen: true, password: null, Renderizacao)
                .GetEnumerator();
            byte[]? png;
            do
            {
                // A falha mata o enumerador do PDFium: a volta de fora abre outro a partir da página seguinte.
                png = Renderizar(imagens);
                proxima++;
                yield return png;
            }
            while (png is not null && proxima < total);
        }
    }

    private static byte[]? Renderizar(IEnumerator<SKBitmap> imagens)
    {
        try
        {
            if (!imagens.MoveNext())
            {
                return null;
            }

            using var bitmap = imagens.Current;
            using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
            return png.ToArray();
        }
        catch (Exception erro) when (erro is not OutOfMemoryException)
        {
            return null;
        }
    }

    public string? LerQr(byte[] png)
    {
        if (qr.Decodificar(png) is { } inteiro)
        {
            return inteiro;
        }

        using var pagina = Cv2.ImDecode(png, ImreadModes.Grayscale);
        if (pagina.Empty())
        {
            return null;
        }

        using var quadrante = new Mat(pagina, new Rect(0, 0, Math.Max(1, pagina.Width / 2), Math.Max(1, pagina.Height / 2)));
        Cv2.ImEncode(".png", quadrante, out var recorte);
        return qr.Decodificar(recorte);
    }

    public byte[] Recortar(byte[] png, Regiao regiao, int ampliacao)
    {
        using var origem = Cv2.ImDecode(png, ImreadModes.Unchanged);
        var x = Math.Clamp(regiao.X, 0, origem.Width - 1);
        var y = Math.Clamp(regiao.Y, 0, origem.Height - 1);
        var area = new Rect(
            x, y, Math.Clamp(regiao.Largura, 1, origem.Width - x), Math.Clamp(regiao.Altura, 1, origem.Height - y));
        using var recorte = new Mat(origem, area);
        using var ampliado = new Mat();
        Cv2.Resize(recorte, ampliado, new OpenCvSharp.Size(0, 0), ampliacao, ampliacao, InterpolationFlags.Cubic);
        Cv2.ImEncode(".png", ampliado, out var saida);
        return saida;
    }

    /// <summary>As falhas do PDFium viram <see cref="InvalidDataException"/>: repetir não adianta.</summary>
    private static T Abrir<T>(Func<T> operacao)
    {
        try
        {
            return operacao();
        }
        catch (Exception erro) when (erro is not OutOfMemoryException)
        {
            throw new InvalidDataException("O PDF não pôde ser aberto.", erro);
        }
    }
}
