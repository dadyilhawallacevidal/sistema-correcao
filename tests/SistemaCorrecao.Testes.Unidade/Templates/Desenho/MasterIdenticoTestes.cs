using System.Security.Cryptography;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Infra.Desenho;
using SkiaSharp;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>
/// SC-005 da 002: um desenho sem cor, fundo, marca d'água nem imagem gera o mesmo master, pixel a pixel, da 0.3.0.
/// Os hashes foram gravados com o código da 0.3.0 dentro da imagem <c>mcr.microsoft.com/dotnet/sdk:10.0</c> com as
/// fontes do <c>Dockerfile</c>; fora dela (outras versões de fonte) o teste é pulado. Rode
/// <c>tests/SistemaCorrecao.Testes.Unidade/Templates/Desenho/hash-no-conteiner.sh</c>.
/// </summary>
public sealed class MasterIdenticoTestes
{
    private static readonly Dictionary<string, string> Hashes = new(StringComparer.Ordinal)
    {
        ["referencia-basico"] = "f62213aeea1d0aeb314fdedbdce1f0dbb35ce3e5c18ab598d04962e93768b5ee",
        ["referencia-grade-dupla"] = "d1eda66f51ecb3d92152c0296f3b7997026511946c10de9120eaeac0e4456e88",
        ["referencia-flags-codigo"] = "80090621b5b88dd09bcdf5d2903b6b26ef4f13996f66b01810234267225aca99",
    };

    [Theory]
    [InlineData("referencia-basico")]
    [InlineData("referencia-grade-dupla")]
    [InlineData("referencia-flags-codigo")]
    public void Desenhar_DocumentoSemRecursosDaVersao2_DeveGerarOsMesmosPixelsDa030(string nome)
    {
        Assert.SkipUnless(
            Environment.GetEnvironmentVariable("SC_AMBIENTE_IMAGEM") == "1",
            "Só no contêiner das fontes da imagem (hash-no-conteiner.sh).");
        var (documento, template) = DesenhosDeTeste.Referencia(nome);

        var master = new DesenhistaDeMaster().Desenhar(
            documento, template.PerfilEfetivo(), new LogosDoDesenho(Cliente: Logo()));

        var obtido = Sha256DosPixels(master.Png);
        Assert.True(obtido == Hashes[nome], $"{nome}: esperado '{Hashes[nome]}', obtido '{obtido}'.");
    }

    /// <summary>Hash do tipo de cor, das dimensões e dos pixels decodificados (o PNG em si não é comparado).</summary>
    private static string Sha256DosPixels(byte[] png)
    {
        using var bitmap = SKBitmap.Decode(png);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(System.Text.Encoding.ASCII.GetBytes($"{bitmap.ColorType}:{bitmap.Width}x{bitmap.Height};"));
        hash.AppendData(bitmap.GetPixelSpan());
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }

    /// <summary>Logo sintético: metade preta, metade cinza.</summary>
    private static ImagemDeLogo Logo()
    {
        using var bitmap = new SKBitmap(100, 100);
        using (var tela = new SKCanvas(bitmap))
        {
            tela.Clear(SKColors.White);
            using var preto = new SKPaint { Color = SKColors.Black };
            using var cinza = new SKPaint { Color = new SKColor(0x66, 0x66, 0x66) };
            tela.DrawRect(0, 0, 50, 100, preto);
            tela.DrawCircle(70, 50, 25, cinza);
        }

        using var dados = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return new ImagemDeLogo(dados.ToArray(), "image/png");
    }
}
