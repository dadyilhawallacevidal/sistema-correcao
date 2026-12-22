using System.Text;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Resultados;
using SistemaCorrecao.Infra.Arquivos;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Arquivos;

public class ProcessadorLogoTestes
{
    private readonly ProcessadorLogo _processador = new();

    private static byte[] Utf8(string texto) => Encoding.UTF8.GetBytes(texto);

    private string Sanitizar(string svg)
        => Encoding.UTF8.GetString(_processador.Processar(Utf8(svg), null).ValorOuLancar().Conteudo);

    private int Status(byte[] conteudo, string? tipo = null)
        => Assert.IsType<ErroAplicacaoException>(_processador.Processar(conteudo, tipo).Falha).Status;

    [Fact]
    public void Processar_PngValido_DeveDetectarOTipoPeloConteudo()
    {
        var png = Imagens.Png(32, 16);

        var logo = _processador.Processar(png, "application/octet-stream").ValorOuLancar();

        Assert.Equal("image/png", logo.TipoConteudo);
        Assert.Equal(64, logo.Hash.Length);
        Assert.Equal(png, logo.Conteudo);
    }

    [Fact]
    public void Processar_JpegValido_DeveAceitar()
        => Assert.Equal("image/jpeg", _processador.Processar(Imagens.Jpeg(40, 20), "image/jpeg").ValorOuLancar().TipoConteudo);

    [Fact]
    public void Processar_ConteudoDiferenteDoTipoDeclarado_DeveResponder415()
        => Assert.Equal(415, Status(Imagens.Png(8, 8), "image/jpeg"));

    [Theory]
    [InlineData("GIF89a-qualquer")]
    [InlineData("texto puro")]
    [InlineData("<html><body/></html>")]
    public void Processar_TipoForaDaLista_DeveResponder415(string conteudo)
        => Assert.Equal(415, Status(Utf8(conteudo)));

    [Fact]
    public void Processar_PngAcimaDaDimensao_DeveResponder400()
        => Assert.Equal(400, Status(Imagens.Png(2001, 10)));

    [Fact]
    public void Processar_PngCorrompido_DeveResponder400()
    {
        var png = Imagens.Png(8, 8);
        png[20] ^= 0xFF;

        Assert.Equal(400, Status(png));
        Assert.Equal(400, Status(Imagens.Png(8, 8)[..30]));
    }

    [Fact]
    public void Processar_JpegTruncado_DeveResponder400()
        => Assert.Equal(400, Status(Imagens.Jpeg(8, 8)[..^2]));

    [Fact]
    public void Processar_AcimaDeUmMegabyte_DeveResponder413()
        => Assert.Equal(413, Status(new byte[1_048_577]));

    [Fact]
    public void Processar_SvgComScriptsEReferencias_DeveSanitizar()
    {
        const string svg = """
            <?xml version="1.0"?>
            <!DOCTYPE svg PUBLIC "-//W3C//DTD SVG 1.1//EN" "http://www.w3.org/Graphics/SVG/1.1/DTD/svg11.dtd">
            <?xml-stylesheet href="http://mal.example/x.css"?>
            <svg xmlns="http://www.w3.org/2000/svg" xmlns:xlink="http://www.w3.org/1999/xlink" viewBox="0 0 10 10" onload="alert(1)">
              <script>alert(2)</script>
              <foreignObject><iframe src="http://mal.example"/></foreignObject>
              <animate attributeName="href" to="javascript:alert(3)"/>
              <set attributeName="x" to="1"/>
              <image href="data:image/png;base64,AAAA"/>
              <a href="javascript:alert(4)"><rect width="1" height="1" onclick="alert(5)"/></a>
              <use xlink:href="http://mal.example/x.svg#a"/>
              <use href="#ok"/>
              <rect id="ok" width="2" height="2" style="fill:url(http://mal.example/p)" fill="url(#g)"/>
              <circle r="1" style="fill:#ff0000" fill="url( 'http://mal.example/q' )"/>
              <style>@import url(http://mal.example/s.css);</style>
              <style>.a{fill:u\72l(http://mal.example/z)}</style>
              <style>.b{fill:#123456}</style>
              <html:body xmlns:html="http://www.w3.org/1999/xhtml">x</html:body>
            </svg>
            """;

        var limpo = Sanitizar(svg);

        foreach (var proibido in new[]
                 {
                     "script", "alert", "foreignObject", "iframe", "animate", "<set", "data:", "javascript", "mal.example",
                     "onload", "onclick", "DOCTYPE", "stylesheet", "@import", "body",
                 })
        {
            Assert.DoesNotContain(proibido, limpo, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("href=\"#ok\"", limpo);
        Assert.Contains("url(#g)", limpo);
        Assert.Contains("fill:#ff0000", limpo);
        Assert.Contains(".b{fill:#123456}", limpo);
    }

    [Theory]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\"><rect/></svg>")]
    [InlineData("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\"><rect></svg>")]
    [InlineData("<!DOCTYPE svg [<!ENTITY e \"x\">]><svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\"><text>&e;</text></svg>")]
    public void Processar_SvgSemDimensaoOuMalFormado_DeveResponder400(string svg)
        => Assert.Equal(400, Status(Utf8(svg)));

    [Fact]
    public void Processar_SvgAninhadoDemais_DeveResponder400()
    {
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\">"
            + string.Concat(Enumerable.Repeat("<g>", 200)) + string.Concat(Enumerable.Repeat("</g>", 200)) + "</svg>";

        Assert.Equal(400, Status(Utf8(svg)));
    }

    private const string Abre = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\">";

    /// <summary>Repete o trecho até encostar no limite de 1 MB do upload.</summary>
    private static string Encher(string trecho, int bytes = 1_040_000)
        => string.Concat(Enumerable.Repeat(trecho, bytes / trecho.Length));

    /// <summary>O prazo corre fora do processamento: uma regressão quadrática falha em vez de travar a suíte.</summary>
    private async Task<Resultado<LogoProcessada>> ProcessarNoPrazo(string svg, int segundos = 3)
    {
        var processamento = Task.Run(() => _processador.Processar(Utf8(svg), null), TestContext.Current.CancellationToken);
        var primeiro = await Task.WhenAny(processamento, Task.Delay(TimeSpan.FromSeconds(segundos), TestContext.Current.CancellationToken));
        Assert.True(primeiro == processamento, $"O SVG de {svg.Length} bytes levou mais de {segundos} s.");
        return await processamento;
    }

    [Theory]
    [InlineData("<rect fill=\"url({0}#a)\"/>")]
    [InlineData("<style>.a{{fill:url({0}#a)}}</style>")]
    public async Task Processar_SvgComEspacosDentroDeUrl_DeveTerminarRapido(string modelo)
    {
        var svg = Abre + string.Format(modelo, new string(' ', 1_040_000)) + "</svg>";

        var resultado = await ProcessarNoPrazo(svg, segundos: 1);

        Assert.Contains("#a)", Encoding.UTF8.GetString(resultado.ValorOuLancar().Conteudo));
    }

    [Theory]
    [InlineData("<rect fill='url( \"#a\")'/>")]
    [InlineData("<rect fill=\"url(  '#a')\"/>")]
    [InlineData("<rect style=\"fill:url( #a)\"/>")]
    [InlineData("<style>.a{fill:url( \"#a\")}</style>")]
    public void Processar_SvgComUrlLocalComEspacos_DevePreservar(string trecho)
        => Assert.Contains("#a", Sanitizar(Abre + trecho + "</svg>"));

    [Fact]
    public async Task Processar_SvgComMilharesDeElementosRecusados_DeveTerminarRapido()
    {
        var svg = Abre + Encher("<g/>", 520_000) + Encher("<x/>", 520_000) + "</svg>";

        var resultado = await ProcessarNoPrazo(svg);

        Assert.DoesNotContain("<x", Encoding.UTF8.GetString(resultado.ValorOuLancar().Conteudo));
    }

    [Theory]
    [InlineData("a<!---->")]
    [InlineData("a<?p?>")]
    public async Task Processar_SvgComTextoPicadoPorComentarios_DeveTerminarRapido(string trecho)
    {
        var svg = Abre + "<text>" + Encher(trecho) + "</text></svg>";

        var limpo = Encoding.UTF8.GetString((await ProcessarNoPrazo(svg)).ValorOuLancar().Conteudo);

        Assert.DoesNotContain("<!--", limpo);
        Assert.DoesNotContain("<?", limpo);
        Assert.Contains("aaaa", limpo);
    }

    [Theory]
    [InlineData("a{0}=\"\" ")]
    [InlineData("on{0}=\"\" ")]
    [InlineData("xmlns:p{0}=\"http://www.w3.org/2000/svg\" ")]
    public async Task Processar_SvgComElementoCheioDeAtributos_DeveRecusarRapido(string modelo)
    {
        var atributos = string.Concat(Enumerable.Range(0, 20_000).Select(i => string.Format(modelo, i)));

        var resultado = await ProcessarNoPrazo(Abre + "<g " + atributos + "/></svg>");

        Assert.Equal(400, Assert.IsType<ErroAplicacaoException>(resultado.Falha).Status);
    }

    [Fact]
    public async Task Processar_SvgComDeclaracoesDeNamespaceRepetidas_DeveTerminarRapido()
    {
        var declaracoes = string.Concat(Enumerable.Range(0, 200)
            .Select(i => $"xmlns:p{i}=\"http://www.w3.org/1999/xlink\" "));
        var aninhado = Encher("<g " + declaracoes + ">", 500_000).Length / (declaracoes.Length + 4);
        var svg = Abre + string.Concat(Enumerable.Repeat("<g " + declaracoes + ">", Math.Min(aninhado, 60)))
            + Encher("<use xml:space=\"preserve\"/>", 400_000)
            + string.Concat(Enumerable.Repeat("</g>", Math.Min(aninhado, 60))) + "</svg>";

        var limpo = Encoding.UTF8.GetString((await ProcessarNoPrazo(svg)).ValorOuLancar().Conteudo);

        Assert.DoesNotContain("xmlns:p", limpo);
    }

    [Theory]
    [InlineData("@im<x>z</x>port \"http://evil.test/a.css\";")]
    [InlineData("@im<g/>port \"http://evil.test/a.css\";")]
    [InlineData("@im<g>z</g>port \"http://evil.test/a.css\";")]
    [InlineData(".a{fill:u<x>z</x>rl(http://evil.test/p)}")]
    [InlineData(".a{fill:u<g/>rl(http://evil.test/p)}")]
    [InlineData(".a{width:expres<x/>sion(alert(1))}")]
    [InlineData(".a{fill:u<!-- -->rl(http://evil.test/p)}")]
    [InlineData(".a{fill:u<![CDATA[rl(http://evil.test/p)}]]>")]
    [InlineData("<g>@import \"http://evil.test/a.css\";</g>")]
    public void Processar_SvgComCssExternoPartidoPorFilhos_NaoDeveDeixarPassar(string css)
    {
        var limpo = Sanitizar(Abre + "<style>" + css + "</style><rect/></svg>");

        foreach (var proibido in new[] { "evil.test", "@import", "url(", "expression" })
        {
            Assert.DoesNotContain(proibido, limpo, StringComparison.OrdinalIgnoreCase);
        }

        Assert.Contains("rect", limpo);
    }

    [Fact]
    public void Processar_SvgComFilhosDentroDeStyle_DeveManterSoOTexto()
    {
        var limpo = Sanitizar(Abre + "<style>.a{fill:<g>x</g><![CDATA[#123456}]]></style></svg>");

        Assert.Contains("<style>.a{fill:#123456}</style>", limpo);
    }
}
