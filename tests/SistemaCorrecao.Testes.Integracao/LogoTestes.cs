using System.Text;

namespace SistemaCorrecao.Testes.Integracao;

public sealed class LogoTestes(ApiFixture api) : TesteDeApi(api)
{
    private Task<HttpResponseMessage> Enviar(byte[] conteudo, string tipo, string parte = "arquivo")
        => M.X.Admin.Http.Enviar("PUT", $"/clientes/{M.A1.Id}/logo", HttpDeTeste.Arquivo(conteudo, tipo, parte));

    private string ArquivoEmDisco => Path.Combine(Api.PastaDeArquivos, "clientes", M.A1.Id, "logo");

    [Fact]
    public async Task Logo_e_entregue_a_anonimo_com_cache_e_cabecalhos_de_seguranca()
    {
        var png = Imagens.Png(32, 16);
        var url = (await Enviar(png, "image/png").Json(200)).Texto("logoUrl");
        var anonimo = Api.Anonimo();

        using var resposta = await anonimo.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(200, (int)resposta.StatusCode);
        Assert.Equal("image/png", resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal(png, await resposta.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.StartsWith(url.Split("?v=")[1], resposta.Headers.ETag!.Tag.Trim('"'), StringComparison.Ordinal);
        Assert.Equal("public, max-age=86400", resposta.Headers.CacheControl!.ToString());
        Assert.Equal("nosniff", resposta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(
            "default-src 'none'; style-src 'unsafe-inline'; sandbox",
            resposta.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("inline", resposta.Content.Headers.ContentDisposition!.DispositionType);

        var condicional = new HttpRequestMessage(HttpMethod.Get, url);
        condicional.Headers.IfNoneMatch.Add(resposta.Headers.ETag);
        using var naoMudou = await anonimo.SendAsync(condicional, TestContext.Current.CancellationToken);
        Assert.Equal(304, (int)naoMudou.StatusCode);
    }

    [Fact]
    public async Task Svg_e_gravado_sanitizado_e_a_url_muda_quando_a_logo_muda()
    {
        var antes = (await M.X.Admin.Http.Enviar("GET", $"/clientes/{M.A1.Id}").Json(200)).Texto("logoUrl");
        var svg = """
            <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 10 10" onload="alert(1)">
              <script>alert(2)</script><image href="http://fora.test/x.png"/><rect width="10" height="10"/>
            </svg>
            """;

        var depois = (await Enviar(Encoding.UTF8.GetBytes(svg), "image/svg+xml").Json(200)).Texto("logoUrl");

        Assert.NotEqual(antes, depois);
        var gravado = await File.ReadAllTextAsync(ArquivoEmDisco, TestContext.Current.CancellationToken);
        Assert.Contains("<rect", gravado);
        Assert.DoesNotContain("script", gravado);
        Assert.DoesNotContain("onload", gravado);
        Assert.DoesNotContain("fora.test", gravado);
    }

    [Fact]
    public async Task Upload_recusado_nao_troca_a_logo()
    {
        var antes = await File.ReadAllBytesAsync(ArquivoEmDisco, TestContext.Current.CancellationToken);

        var grande = await Enviar(new byte[1_048_577], "image/png").Json(413);
        Assert.Equal("arquivo-grande", grande.Texto("codigo"));
        await Enviar(new byte[3_000_000], "image/png").Json(413);
        await Enviar(Encoding.ASCII.GetBytes("GIF89a......"), "image/gif").Json(415);
        await Enviar(Imagens.Png(8, 8), "image/jpeg").Json(415);
        await Enviar(Imagens.Png(2001, 8), "image/png").Json(400);
        await Enviar(Imagens.Png(8, 8), "image/png", parte: "outra").Json(400);
        await M.X.Admin.Http.Enviar("PUT", $"/clientes/{M.A1.Id}/logo", new { arquivo = "x" }).Json(415);

        Assert.Equal(antes, await File.ReadAllBytesAsync(ArquivoEmDisco, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Jpeg_e_aceito_e_a_remocao_apaga_o_arquivo()
    {
        await Enviar(Imagens.Jpeg(100, 50), "image/jpeg").Json(200);
        using (var resposta = await Api.Anonimo().Enviar("GET", $"/clientes/{M.A1.Id}/logo"))
        {
            Assert.Equal("image/jpeg", resposta.Content.Headers.ContentType!.MediaType);
        }

        await M.X.Admin.Http.Enviar("DELETE", $"/clientes/{M.A1.Id}/logo").Json(204);
        await M.X.Admin.Http.Enviar("DELETE", $"/clientes/{M.A1.Id}/logo").Json(204);

        Assert.False(File.Exists(ArquivoEmDisco));
        await Api.Anonimo().Enviar("GET", $"/clientes/{M.A1.Id}/logo").Json(404);
        var cliente = await M.X.Admin.Http.Enviar("GET", $"/clientes/{M.A1.Id}").Json(200);
        Assert.Equal(JsonValueKind.Null, cliente.GetProperty("logoUrl").ValueKind);
    }
}
