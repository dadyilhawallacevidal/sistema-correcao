using System.Buffers.Binary;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>Conferência do master pelo conteúdo, sem decodificar a imagem.</summary>
public static class ImagemHelper
{
    public const int LarguraMinima = 1000;
    public const int LarguraMaxima = 10000;
    public const long MaximoDePixels = 150_000_000;
    private const double ProporcaoMaxima = 5;
    private const double ToleranciaDeProporcao = 0.01;

    private static ReadOnlySpan<byte> AssinaturaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>Largura e altura do IHDR; nulo se não é PNG.</summary>
    public static (int Largura, int Altura)? DimensoesPng(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 24 || !bytes.StartsWith(AssinaturaPng) || !bytes.Slice(12, 4).SequenceEqual("IHDR"u8))
        {
            return null;
        }

        var largura = BinaryPrimitives.ReadInt32BigEndian(bytes[16..]);
        var altura = BinaryPrimitives.ReadInt32BigEndian(bytes[20..]);
        return largura > 0 && altura > 0 ? (largura, altura) : null;
    }

    /// <summary>Mensagem do limite violado, ou nulo se as dimensões servem.</summary>
    public static string? ProblemaDeDimensoes(int largura, int altura)
    {
        if (largura is < LarguraMinima or > LarguraMaxima)
        {
            return $"A largura deve ficar entre {LarguraMinima} e {LarguraMaxima} px.";
        }

        return (double)altura / largura > ProporcaoMaxima || (double)largura / altura > ProporcaoMaxima
            || (long)largura * altura > MaximoDePixels
                ? "A imagem não tem proporção ou tamanho de uma página."
                : null;
    }

    public static bool MesmaProporcao(int largura, int altura, int larguraEsperada, int alturaEsperada)
    {
        var esperada = (double)larguraEsperada / alturaEsperada;
        return Math.Abs(((double)largura / altura) - esperada) / esperada <= ToleranciaDeProporcao;
    }
}
