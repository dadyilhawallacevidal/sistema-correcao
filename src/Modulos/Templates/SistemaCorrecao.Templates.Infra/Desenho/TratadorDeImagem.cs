using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SkiaSharp;

namespace SistemaCorrecao.Templates.Infra.Desenho;

/// <summary>
/// Regrava a imagem enviada em PNG, com a orientação do EXIF aplicada e sem metadados, com o lado maior de no
/// máximo <see cref="ImagemDeTemplate.LadoMaximo"/>. Sem estado.
/// </summary>
public sealed class TratadorDeImagem : ITratadorDeImagem
{
    public ImagemDoDesenho? Normalizar(byte[] conteudo)
    {
        var bitmap = LogoHelper.Decodificar(conteudo);
        if (bitmap is null)
        {
            return null;
        }

        using (bitmap)
        {
            var escala = Math.Min(1.0, (double)ImagemDeTemplate.LadoMaximo / Math.Max(bitmap.Width, bitmap.Height));
            if (escala >= 1)
            {
                return Codificar(bitmap);
            }

            using var reduzido = bitmap.Resize(
                new SKImageInfo(
                    Math.Max(1, (int)Math.Round(bitmap.Width * escala)),
                    Math.Max(1, (int)Math.Round(bitmap.Height * escala)),
                    bitmap.ColorType,
                    bitmap.AlphaType),
                new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            return reduzido is null ? null : Codificar(reduzido);
        }
    }

    private static ImagemDoDesenho Codificar(SKBitmap bitmap)
    {
        using var imagem = SKImage.FromBitmap(bitmap);
        using var png = imagem.Encode(SKEncodedImageFormat.Png, 100);
        return new ImagemDoDesenho(png.ToArray(), bitmap.Width, bitmap.Height);
    }
}
