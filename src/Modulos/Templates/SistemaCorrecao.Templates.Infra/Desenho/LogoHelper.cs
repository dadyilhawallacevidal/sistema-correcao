using SkiaSharp;

namespace SistemaCorrecao.Templates.Infra.Desenho;

/// <summary>
/// O logo é arquivo do usuário: as dimensões são lidas antes de decodificar (um PNG pequeno pode declarar bilhões de
/// pixels) e a orientação do EXIF é aplicada, como o navegador faz.
/// </summary>
public static class LogoHelper
{
    public const int LadoMaximo = 4000;

    /// <summary>Largura e altura como o logo aparece; nulo quando não é imagem ou passa do teto.</summary>
    public static SKSizeI? Dimensoes(byte[] conteudo)
    {
        using var dados = SKData.CreateCopy(conteudo);
        using var codec = SKCodec.Create(dados);
        return codec is null ? null : Dimensoes(codec);
    }

    /// <summary>A imagem já orientada; nulo nas mesmas condições de <see cref="Dimensoes(byte[])"/>.</summary>
    public static SKBitmap? Decodificar(byte[] conteudo)
    {
        using var dados = SKData.CreateCopy(conteudo);
        using var codec = SKCodec.Create(dados);
        if (codec is null || Dimensoes(codec) is not { } tamanho)
        {
            return null;
        }

        var bruta = SKBitmap.Decode(codec);
        if (bruta is null || codec.EncodedOrigin == SKEncodedOrigin.TopLeft)
        {
            return bruta;
        }

        using (bruta)
        {
            var orientada = new SKBitmap(tamanho.Width, tamanho.Height);
            using var tela = new SKCanvas(orientada);
            using var imagem = SKImage.FromBitmap(bruta);
            tela.Clear(SKColors.Transparent);
            tela.SetMatrix(Orientacao(codec.EncodedOrigin, tamanho.Width, tamanho.Height));
            tela.DrawImage(imagem, 0, 0, new SKSamplingOptions(SKFilterMode.Nearest));
            tela.Flush();
            return orientada;
        }
    }

    /// <summary>A imagem decodificada e, se for maior que o alvo nas duas medidas, reduzida a ele.</summary>
    public static SKBitmap? Reduzida(byte[] conteudo, SKSizeI alvo)
    {
        var bitmap = Decodificar(conteudo);
        if (bitmap is null || bitmap.Width <= alvo.Width || bitmap.Height <= alvo.Height)
        {
            return bitmap;
        }

        using (bitmap)
        {
            return bitmap.Resize(
                new SKImageInfo(Math.Max(1, alvo.Width), Math.Max(1, alvo.Height), bitmap.ColorType, bitmap.AlphaType),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        }
    }

    private static SKSizeI? Dimensoes(SKCodec codec)
    {
        var (largura, altura) = (codec.Info.Width, codec.Info.Height);
        if (largura is < 1 or > LadoMaximo || altura is < 1 or > LadoMaximo)
        {
            return null;
        }

        // Da quinta orientação em diante a imagem gravada está deitada.
        return codec.EncodedOrigin >= SKEncodedOrigin.LeftTop
            ? new SKSizeI(altura, largura)
            : new SKSizeI(largura, altura);
    }

    /// <summary>A matriz do Skia para cada orientação (<c>SkEncodedOriginToMatrix</c>), com o tamanho já orientado.</summary>
    private static SKMatrix Orientacao(SKEncodedOrigin origem, int largura, int altura) => origem switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, largura, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, largura, 0, -1, altura, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, altura, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, largura, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, largura, -1, 0, altura, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, altura, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
