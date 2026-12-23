using Microsoft.Extensions.Options;

namespace SistemaCorrecao.Testes.Integracao;

[Collection(ColecaoApi.Nome)]
public sealed class InfraestruturaTestes(ApiFixture api)
{
    private const string BancoForaDoAr =
        "Host=127.0.0.1;Port=1;Database=nenhum;Username=ninguem;Password=nada;Timeout=2";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_responde_no_formato_do_contrato()
    {
        var vivo = await api.Anonimo().Enviar("GET", "/health").Json(200);
        var pronto = await api.Anonimo().Enviar("GET", "/health/ready").Json(200);

        Assert.Equal("Saudavel", vivo.Texto("status"));
        Assert.Equal("0.3.0", vivo.Texto("versao"));
        Assert.EndsWith("Z", vivo.Texto("horaServidor"), StringComparison.Ordinal);
        Assert.Equal("Saudavel", pronto.Texto("componentes.banco"));
        Assert.Equal("Saudavel", pronto.Texto("componentes.armazenamento"));
    }

    [Fact]
    public async Task Sem_banco_o_processo_vive_nao_fica_pronto_e_o_erro_nao_vaza_detalhe()
    {
        await using var fabrica = api.CriarFabrica(new()
        {
            ["ConnectionStrings:Principal"] = BancoForaDoAr,
            ["Banco:MigrarNaInicializacao"] = "false",
            ["AdminGeral:Email"] = "",
            ["AdminGeral:Senha"] = "",
        });
        var http = fabrica.CreateClient();

        await http.Enviar("GET", "/health").Json(200);
        var pronto = await http.Enviar("GET", "/health/ready").Json(503);
        Assert.Equal("Degradado", pronto.Texto("status"));
        Assert.Equal("Degradado", pronto.Texto("componentes.banco"));

        var erro = await http.Enviar("POST", "/auth/login", new { email = "a@b.test", senha = "Qualquer-123" }).Json(500);
        Assert.Equal("erro-interno", erro.Texto("codigo"));
        foreach (var vazamento in new[] { "127.0.0.1", "ninguem", "Npgsql", "Postgres", "Exception", " at " })
        {
            Assert.DoesNotContain(vazamento, erro.GetRawText(), StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Armazenamento_quebrado_deixa_a_API_degradada()
    {
        var arquivo = Path.GetTempFileName();
        try
        {
            await using var fabrica = api.CriarFabrica(new() { ["Armazenamento:Caminho"] = arquivo });

            var pronto = await fabrica.CreateClient().Enviar("GET", "/health/ready").Json(503);

            Assert.Equal("Degradado", pronto.Texto("componentes.armazenamento"));
            Assert.Equal("Saudavel", pronto.Texto("componentes.banco"));
        }
        finally
        {
            File.Delete(arquivo);
        }
    }

    [Theory]
    [InlineData("Production", "APENAS-DESENVOLVIMENTO-chave-hs256-nao-usar-em-producao-0001")]
    [InlineData("Testing", "curta")]
    public void Chave_jwt_de_desenvolvimento_ou_curta_impede_a_subida(string ambiente, string chave)
    {
        using var fabrica = api.CriarFabrica(new() { ["Jwt:Chave"] = chave }, ambiente);

        var erro = Record.Exception(() => fabrica.CreateClient());

        Assert.IsType<OptionsValidationException>(erro);
    }

    [Fact]
    public async Task CORS_libera_so_a_origem_do_Angular()
    {
        async Task<IEnumerable<string>?> OrigemLiberada(string origem)
        {
            var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/auth/login");
            preflight.Headers.Add("Origin", origem);
            preflight.Headers.Add("Access-Control-Request-Method", "POST");
            using var resposta = await api.Anonimo().SendAsync(preflight, Ct);
            return resposta.Headers.TryGetValues("Access-Control-Allow-Origin", out var v) ? v : null;
        }

        Assert.Equal(["http://localhost:4200"], await OrigemLiberada("http://localhost:4200"));
        Assert.Null(await OrigemLiberada("http://malicioso.test"));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Testing")]
    public void Fora_de_Development_sem_origem_de_CORS_a_API_nao_sobe(string ambiente)
    {
        using var fabrica = api.CriarFabrica(new() { ["Cors:Origens:0"] = null }, ambiente);

        var erro = Record.Exception(() => fabrica.CreateClient());

        Assert.Contains("Cors__Origens__0", Assert.IsType<InvalidOperationException>(erro).Message);
    }

    [Theory]
    [InlineData("Development", null, "http://localhost:4200", true)]
    [InlineData("Production", "https://app.cliente.test", "https://app.cliente.test", true)]
    [InlineData("Production", "https://app.cliente.test", "http://localhost:4200", false)]
    public async Task Origem_de_CORS_so_tem_padrao_em_Development(
        string ambiente, string? configurada, string origem, bool liberada)
    {
        await using var fabrica = api.CriarFabrica(new() { ["Cors:Origens:0"] = configurada }, ambiente);
        var preflight = new HttpRequestMessage(HttpMethod.Options, "/api/v1/auth/login");
        preflight.Headers.Add("Origin", origem);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");

        using var resposta = await fabrica.CreateClient().SendAsync(preflight, Ct);

        Assert.Equal(liberada, resposta.Headers.Contains("Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData("rastreio-123", true)]
    [InlineData("injecao <script>", false)]
    public async Task Toda_resposta_traz_correlation_id(string enviado, bool mantido)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Get, "/api/v1/nao-existe");
        requisicao.Headers.TryAddWithoutValidation("X-Correlation-Id", enviado);

        using var resposta = await api.Anonimo().SendAsync(requisicao, Ct);

        var devolvido = resposta.Headers.GetValues("X-Correlation-Id").Single();
        Assert.Equal(mantido, devolvido == enviado);
        Assert.Equal("nosniff", resposta.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("application/problem+json", resposta.Content.Headers.ContentType!.MediaType);
    }

    [Theory]
    [InlineData("GET", "/nao-existe", 404, "nao-encontrado")]
    [InlineData("PATCH", "/health", 405, null)]
    [InlineData("GET", "/empresas/abc/logo", 400, "requisicao-invalida")]
    public async Task Erros_do_protocolo_tambem_sao_ProblemDetails(string metodo, string rota, int status, string? codigo)
    {
        var problema = await api.Anonimo().Enviar(metodo, rota).Json(status);

        Assert.Equal(status, problema.GetProperty("status").GetInt32());
        Assert.Equal("urn:sc:problema:" + problema.Texto("codigo"), problema.Texto("type"));
        Assert.Equal("/api/v1" + rota, problema.Texto("instance"));
        Assert.False(string.IsNullOrEmpty(problema.Texto("traceId")));
        if (codigo is not null)
        {
            Assert.Equal(codigo, problema.Texto("codigo"));
        }
    }

    [Fact]
    public async Task Json_malformado_responde_400()
    {
        using var corpo = new StringContent("{x", System.Text.Encoding.UTF8, "application/json");

        var problema = await api.Anonimo().Enviar("POST", "/auth/login", corpo).Json(400);

        Assert.Equal("requisicao-invalida", problema.Texto("codigo"));
    }
}
