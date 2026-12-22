namespace SistemaCorrecao.Testes.Integracao;

/// <summary>A API serve o Angular compilado sem perder o comportamento das rotas da API.</summary>
public sealed class SpaTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Serve_o_index_nas_rotas_do_Angular_e_mantem_404_na_API()
    {
        var pasta = Directory.CreateTempSubdirectory("sc-spa-").FullName;
        try
        {
            await File.WriteAllTextAsync(Path.Combine(pasta, "index.html"), "<html>aplicacao-angular</html>", Ct);
            await File.WriteAllTextAsync(Path.Combine(pasta, "main-abc.js"), "console.log(1)", Ct);
            await using var fabrica = Api.CriarFabrica(new() { ["webroot"] = pasta });
            var anonimo = fabrica.CreateClient();

            foreach (var rota in new[] { "/", "/index.html", "/entrar", "/simulados/123/resultados", "/apiario" })
            {
                using var pagina = await anonimo.GetAsync(rota, Ct);
                Assert.Equal(200, (int)pagina.StatusCode);
                Assert.Contains("aplicacao-angular", await pagina.Content.ReadAsStringAsync(Ct), StringComparison.Ordinal);
                Assert.True(pagina.Headers.CacheControl!.NoCache, rota);
            }

            using (var script = await anonimo.GetAsync("/main-abc.js", Ct))
            {
                Assert.Equal(200, (int)script.StatusCode);
                Assert.Equal("text/javascript", script.Content.Headers.ContentType!.MediaType);
            }

            var comToken = Escopos.Como(fabrica, M.A1.Admin.Http);
            foreach (var rota in new[] { "/api/v1/nao-existe", "/api", "/hangfire-nao/x.png" })
            {
                using var inexistente = await comToken.GetAsync(rota, Ct);
                Assert.True((int)inexistente.StatusCode == 404, $"{rota}: {(int)inexistente.StatusCode}");
                Assert.Equal("application/problem+json", inexistente.Content.Headers.ContentType!.MediaType);
            }

            // Sem token o desconhecido da API também não vira página: continua 404.
            using var semToken = await anonimo.GetAsync("/api/v1/nao-existe", Ct);
            Assert.Equal(404, (int)semToken.StatusCode);
            using var metodo = await comToken.PostAsync("/api/v1/health", null, Ct);
            Assert.Equal(405, (int)metodo.StatusCode);
        }
        finally
        {
            Directory.Delete(pasta, recursive: true);
        }
    }
}
