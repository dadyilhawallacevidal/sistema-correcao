using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using SistemaCorrecao.Api.Http;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Api.Seguranca;

/// <summary>
/// Teto de tentativas de login por IP, para quem troca de e-mail a cada tentativa. Fica em memória,
/// por instância; o bloqueio por e-mail (no banco) continua valendo.
/// </summary>
public static class LimiteDeLogin
{
    public const string Politica = "login";
    private const int TentativasPadrao = 20;
    private static readonly TimeSpan Janela = TimeSpan.FromMinutes(15);

    public static IServiceCollection AdicionarLimiteDeLogin(this IServiceCollection services, IConfiguration configuracao)
    {
        var tentativas = configuracao.GetValue("Seguranca:TentativasPorIp", TentativasPadrao);
        if (tentativas <= 0)
        {
            throw new InvalidOperationException("Seguranca__TentativasPorIp deve ser maior que zero.");
        }

        // Só o X-Forwarded-For de um proxy confiável vale. O da própria máquina já é confiável.
        var proxies = configuracao.GetSection("Proxy:Confiaveis").Get<string[]>() ?? [];
        services.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
            foreach (var proxy in proxies.Where(p => !string.IsNullOrWhiteSpace(p)))
            {
                o.KnownProxies.Add(IPAddress.Parse(proxy));
            }
        });

        services.AddRateLimiter(o =>
        {
            o.AddPolicy(Politica, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "sem-ip",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = tentativas, Window = Janela, QueueLimit = 0 }));
            o.OnRejected = async (contexto, _) =>
            {
                var espera = contexto.Lease.TryGetMetadata(MetadataName.RetryAfter, out var informado) ? informado : Janela;
                await ProblemaHttp.EscreverAsync(contexto.HttpContext, Erro.MuitasTentativas(espera));
            };
        });

        return services;
    }
}
