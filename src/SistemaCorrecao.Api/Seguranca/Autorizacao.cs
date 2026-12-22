using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SistemaCorrecao.Api.Http;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Identidade.Infra;

namespace SistemaCorrecao.Api.Seguranca;

[AttributeUsage(AttributeTargets.Method)]
public sealed class PermiteTrocaSenhaPendenteAttribute : Attribute;

/// <summary>Logout é idempotente: aceita o token de uma sessão já encerrada.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PermiteSessaoRevogadaAttribute : Attribute;

public static class RegistroSeguranca
{
    public const string MarcaDeChaveDeDesenvolvimento = "APENAS-DESENVOLVIMENTO";

    public static IServiceCollection AdicionarSeguranca(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddOptions<OpcoesJwt>()
            .Bind(configuracao.GetSection(OpcoesJwt.Secao))
            .Validate(
                o => Encoding.UTF8.GetByteCount(o.Chave) >= OpcoesJwt.ChaveMinimaBytes,
                "Defina Jwt__Chave com pelo menos 32 bytes.")
            .Validate<IHostEnvironment>(
                (o, ambiente) => ambiente.IsDevelopment()
                    || !o.Chave.Contains(MarcaDeChaveDeDesenvolvimento, StringComparison.Ordinal),
                "A chave JWT de desenvolvimento não pode ser usada fora de Development.")
            .ValidateOnStart();
        services.Configure<OpcoesSenha>(configuracao.GetSection(OpcoesSenha.Secao));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OpcoesJwt>>((opcoes, jwt) => Configurar(opcoes, jwt.Value));

        services.AddAuthorizationBuilder()
            .AddPolicy(Politicas.Leitor, p => ExigirPerfil(p, Perfil.Leitor))
            .AddPolicy(Politicas.Operador, p => ExigirPerfil(p, Perfil.Operador))
            .AddPolicy(Politicas.AdminCliente, p => ExigirPerfil(p, Perfil.AdminCliente))
            .AddPolicy(Politicas.AdminEmpresa, p => ExigirPerfil(p, Perfil.AdminEmpresa))
            .AddPolicy(Politicas.AdminGeral, p => ExigirPerfil(p, Perfil.AdminGeral))
            // Rota sem atributo exige login; para abrir, [AllowAnonymous] explícito.
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAssertion(ExigeLoginEmRotaReal).Build());

        return services;
    }

    /// <summary>
    /// O mesmo que <c>RequireAuthenticatedUser</c>, mas só quando há rota: sem isto, endereço que não
    /// existe (404) e método errado (405) passariam a responder 401.
    /// </summary>
    private static bool ExigeLoginEmRotaReal(AuthorizationHandlerContext contexto)
        => contexto.User.Identity?.IsAuthenticated == true
            || (contexto.Resource is HttpContext http && http.GetEndpoint() is not RouteEndpoint);

    private static void ExigirPerfil(AuthorizationPolicyBuilder politica, Perfil minimo)
        => politica.RequireAuthenticatedUser()
            .RequireRole(Enum.GetValues<Perfil>().Where(p => p >= minimo).Select(p => p.ToString()));

    private static void Configurar(JwtBearerOptions opcoes, OpcoesJwt jwt)
    {
        opcoes.MapInboundClaims = false;
        opcoes.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Emissor,
            ValidAudience = jwt.Audiencia,
            IssuerSigningKey = jwt.ChaveDeAssinatura(),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuerSigningKey = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "perfil",
        };
        opcoes.Events = new JwtBearerEvents
        {
            OnMessageReceived = contexto =>
            {
                // O navegador abre o painel de jobs sem o cabeçalho: ali, e só ali, vale o cookie.
                if (contexto.Request.Path.StartsWithSegments(PainelDeJobs.Caminho)
                    && string.IsNullOrEmpty(contexto.Request.Headers.Authorization))
                {
                    contexto.Token = contexto.Request.Cookies[PainelDeJobs.Cookie];
                }

                return Task.CompletedTask;
            },
            OnChallenge = async contexto =>
            {
                contexto.HandleResponse();
                contexto.Response.Headers.WWWAuthenticate = "Bearer";
                await ProblemaHttp.EscreverAsync(contexto.HttpContext, Erro.NaoAutenticado());
            },
            OnForbidden = contexto => ProblemaHttp.EscreverAsync(contexto.HttpContext, Erro.AcessoNegado()),
        };
    }
}
