using SistemaCorrecao.Comum.Fontes;
using SkiaSharp;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>As seis famílias do cartão nas quatro variantes (research R2): arquivos reais, sem sintetizar estilo.</summary>
public sealed class FontesDoCartaoTestes
{
    [Fact]
    public void Arquivos_ListaFechada_DeveTerAs24VariantesDasSeisFamilias()
    {
        Assert.Equal(
            ["DejaVu Sans", "DejaVu Serif", "DejaVu Sans Mono", "Liberation Sans", "Liberation Serif", "Liberation Mono"],
            FontesDejaVu.Familias);
        Assert.Equal(24, FontesDejaVu.Arquivos.Distinct(StringComparer.Ordinal).Count());
        Assert.All(FontesDejaVu.Arquivos, a => Assert.True(File.Exists(FontesDejaVu.Caminho(a)), a));
    }

    [Theory]
    [InlineData("DejaVu Sans", false, false, "DejaVuSans.ttf")]
    [InlineData("DejaVu Sans", true, true, "DejaVuSans-BoldOblique.ttf")]
    [InlineData("DejaVu Serif", false, true, "DejaVuSerif-Italic.ttf")]
    [InlineData("DejaVu Sans Mono", false, true, "DejaVuSansMono-Oblique.ttf")]
    [InlineData("Liberation Sans", false, false, "LiberationSans-Regular.ttf")]
    [InlineData("Liberation Serif", true, false, "LiberationSerif-Bold.ttf")]
    [InlineData("Liberation Mono", true, true, "LiberationMono-BoldItalic.ttf")]
    public void NomeDoArquivo_DeveSeguirOPadraoDeCadaFamilia(string familia, bool negrito, bool italico, string esperado)
        => Assert.Equal(esperado, FontesDejaVu.NomeDoArquivo(familia, negrito, italico));

    [Fact]
    public void Obter_CadaVariante_DeveCarregarAFonteDoArquivoComOEstilo()
    {
        foreach (var familia in FontesDejaVu.Familias)
        {
            foreach (var (negrito, italico) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                var fonte = FontesDejaVu.Obter(familia, negrito, italico);

                Assert.Equal(familia, fonte.FamilyName);
                Assert.Equal(negrito, fonte.FontWeight >= (int)SKFontStyleWeight.SemiBold);
                Assert.Equal(italico, fonte.FontSlant != SKFontStyleSlant.Upright);
                Assert.Same(fonte, FontesDejaVu.Obter(familia, negrito, italico));
            }
        }
    }

    [Fact]
    public void Obter_SoComNegrito_DeveContinuarSendoADejaVuSans()
    {
        Assert.Same(FontesDejaVu.Obter("DejaVu Sans", false, false), FontesDejaVu.Obter(negrito: false));
        Assert.Same(FontesDejaVu.Obter("DejaVu Sans", true, false), FontesDejaVu.Obter(negrito: true));
    }

    [Theory]
    [InlineData("Arial")]
    [InlineData("dejavu sans")]
    [InlineData("")]
    public void Obter_FamiliaForaDaLista_DeveLancarArgumentException(string familia)
        => Assert.Throws<ArgumentException>(() => FontesDejaVu.Obter(familia, false, false));

    [Theory]
    [InlineData("Outra.ttf")]
    [InlineData("../DejaVuSans.ttf")]
    public void Caminho_ArquivoForaDaLista_DeveLancarArgumentException(string arquivo)
        => Assert.Throws<ArgumentException>(() => FontesDejaVu.Caminho(arquivo));
}
