using System.Net.Http.Headers;
using System.Text;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Contra um Kestrel de verdade: o TestServer não aplica limite de corpo.</summary>
public sealed class LimiteDeCorpoTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private WebApplicationFactory<Program> NoKestrel()
    {
        var fabrica = Api.CriarFabrica();
        fabrica.UseKestrel(0);
        fabrica.StartServer();
        return fabrica;
    }

    /// <summary>
    /// Com a máquina carregada, o prazo padrão de 1 s do <c>Expect: 100-continue</c> vence, o corpo sobe
    /// mesmo assim e o teste falha com "broken pipe" em vez de ler o 413.
    /// </summary>
    private static HttpClient Cliente(WebApplicationFactory<Program> fabrica)
    {
        using var modelo = fabrica.CreateClient();
        return new HttpClient(new SocketsHttpHandler { Expect100ContinueTimeout = TimeSpan.FromSeconds(60) })
        {
            BaseAddress = modelo.BaseAddress,
        };
    }

    private static async Task<HttpResponseMessage> Enviar(
        HttpClient http, HttpMethod metodo, string rota, HttpContent corpo, string? token = null)
    {
        var requisicao = new HttpRequestMessage(metodo, "/api/v1" + rota) { Content = corpo };
        // O servidor recusa pelo tamanho declarado, antes de o corpo subir.
        requisicao.Headers.ExpectContinue = true;
        if (token is not null)
        {
            requisicao.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return await http.SendAsync(requisicao, Ct);
    }

    private static StringContent Login(int bytes)
        => new($"{{\"email\":\"a@b.test\",\"senha\":\"{new string('x', bytes)}\"}}", Encoding.UTF8, "application/json");

    [Theory]
    [InlineData("/auth/login", 300 * 1024)]
    [InlineData("/auth/login", 20 * 1024 * 1024)]
    [InlineData("/auth/refresh", 300 * 1024)]
    public async Task Corpo_acima_de_256_KB_responde_413(string rota, int bytes)
    {
        await using var fabrica = NoKestrel();

        using var resposta = await Enviar(Cliente(fabrica), HttpMethod.Post, rota, Login(bytes));

        Assert.Equal(413, (int)resposta.StatusCode);
        var corpo = await resposta.Content.ReadAsStringAsync(Ct);
        Assert.Contains("arquivo-grande", corpo);
        Assert.DoesNotContain("1 MB", corpo);
    }

    [Fact]
    public async Task Rota_de_logo_continua_aceitando_ate_1_MB()
    {
        await using var fabrica = NoKestrel();
        var svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\"><title>"
            + new string('a', 700 * 1024) + "</title></svg>";

        using var resposta = await Enviar(
            Cliente(fabrica),
            HttpMethod.Put,
            $"/clientes/{M.A1.Id}/logo",
            HttpDeTeste.Arquivo(Encoding.UTF8.GetBytes(svg), "image/svg+xml"),
            M.X.Admin.AccessToken);

        Assert.Equal(200, (int)resposta.StatusCode);
    }
}
