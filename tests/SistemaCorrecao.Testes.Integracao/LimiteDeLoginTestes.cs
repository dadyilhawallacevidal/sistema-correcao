using System.Collections.Concurrent;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Força bruta: o bloqueio por e-mail vale em paralelo e há um teto de tentativas por IP.</summary>
public sealed class LimiteDeLoginTestes(ApiFixture api) : TesteDeApi(api)
{
    private const string CabecalhoDoIp = "X-Teste-Ip";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<IReadOnlyCollection<int>> EmParalelo(Func<Task<HttpResponseMessage>> chamada, int vezes = 40)
    {
        var status = new ConcurrentBag<int>();
        await Parallel.ForEachAsync(
            Enumerable.Range(0, vezes),
            new ParallelOptions { MaxDegreeOfParallelism = vezes, CancellationToken = Ct },
            async (_, _) =>
            {
                using var resposta = await chamada();
                status.Add((int)resposta.StatusCode);
            });
        return status;
    }

    [Fact]
    public async Task Quarenta_logins_errados_ao_mesmo_tempo_so_conferem_cinco_senhas()
    {
        var status = await EmParalelo(() => Api.Anonimo().Enviar("POST", "/auth/login",
            new { email = M.A1.Leitor.Email, senha = "Senha-Errada-2026", dominio = M.A1.Dominio }));

        Assert.Equal(5, status.Count(s => s == 401));
        Assert.Equal(35, status.Count(s => s == 429));
    }

    [Fact]
    public async Task Quarenta_trocas_de_senha_erradas_ao_mesmo_tempo_so_conferem_cinco()
    {
        var status = await EmParalelo(() => M.A1.Leitor.Http.Enviar("POST", "/auth/trocar-senha",
            new { senhaAtual = "Senha-Errada-2026", novaSenha = "Nova-Senha-2026" }));

        Assert.Equal(5, status.Count(s => s == 401));
        Assert.Equal(35, status.Count(s => s == 429));
    }

    /// <summary>Teto padrão da aplicação, com o IP da conexão escolhido pelo teste.</summary>
    private WebApplicationFactory<Program> ComTetoPadrao(string? proxy = null)
        => Api.CriarFabrica(new() { ["Seguranca:TentativasPorIp"] = null, ["Proxy:Confiaveis:0"] = proxy })
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IStartupFilter, IpDaConexao>()));

    private static async Task<HttpResponseMessage> Tentar(HttpClient http, string ip, int numero, string? encaminhadoPor = null)
    {
        var requisicao = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/login")
        {
            Content = System.Net.Http.Json.JsonContent.Create(
                new { email = $"ninguem-{numero}-{Guid.NewGuid():N}@x.test", senha = "Senha-Errada-2026" }),
        };
        requisicao.Headers.Add(CabecalhoDoIp, ip);
        if (encaminhadoPor is not null)
        {
            requisicao.Headers.Add("X-Forwarded-For", encaminhadoPor);
        }

        return await http.SendAsync(requisicao, Ct);
    }

    [Fact]
    public async Task Vinte_tentativas_por_ip_em_quinze_minutos_mesmo_trocando_de_email()
    {
        await using var fabrica = ComTetoPadrao();
        var http = fabrica.CreateClient();

        for (var i = 0; i < 20; i++)
        {
            // Um X-Forwarded-For de quem não é proxy confiável não abre uma cota nova.
            using var aceita = await Tentar(http, "203.0.113.7", i, encaminhadoPor: $"198.51.100.{i}");
            Assert.Equal(401, (int)aceita.StatusCode);
        }

        using var recusada = await Tentar(http, "203.0.113.7", 20, encaminhadoPor: "198.51.100.200");
        Assert.Equal(429, (int)recusada.StatusCode);
        Assert.InRange(recusada.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(15));
        Assert.Contains("muitas-tentativas", await recusada.Content.ReadAsStringAsync(Ct));

        using var outroIp = await Tentar(http, "203.0.113.8", 21);
        Assert.Equal(401, (int)outroIp.StatusCode);
    }

    [Fact]
    public async Task Atras_de_proxy_confiavel_a_cota_e_do_cliente_e_nao_do_proxy()
    {
        await using var fabrica = ComTetoPadrao(proxy: "10.0.0.9");
        var http = fabrica.CreateClient();

        for (var i = 0; i < 30; i++)
        {
            using var resposta = await Tentar(http, "10.0.0.9", i, encaminhadoPor: $"198.51.100.{i}");
            Assert.Equal(401, (int)resposta.StatusCode);
        }
    }

    private sealed class IpDaConexao : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> proximo) => app =>
        {
            app.Use((http, seguinte) =>
            {
                if (IPAddress.TryParse(http.Request.Headers[CabecalhoDoIp], out var ip))
                {
                    http.Connection.RemoteIpAddress = ip;
                }

                return seguinte(http);
            });
            proximo(app);
        };
    }
}
