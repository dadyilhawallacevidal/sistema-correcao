using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SistemaCorrecao.Api.Http;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Identidade.Infra;

namespace SistemaCorrecao.Api.Seguranca;

/// <summary>Perfil mínimo: a ordem do perfil do token deve ser maior ou igual à exigida.</summary>
public static class Politicas
{
    public const string Leitor = "perfil-minimo-leitor";
    public const string AdminCliente = "perfil-minimo-admin-cliente";
    public const string AdminEmpresa = "perfil-minimo-admin-empresa";
    public const string AdminGeral = "perfil-minimo-admin-geral";
}

[AttributeUsage(AttributeTargets.Method)]
public sealed class PermiteTrocaSenhaPendenteAttribute : Attribute;

/// <summary>Logout é idempotente: aceita o token de uma sessão já encerrada.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class PermiteSessaoRevogadaAttribute : Attribute;

/// <summary>Endpoints de dado de cliente: exigem <c>cliente_id</c> no token.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ExigeClienteAtivoAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var contexto = context.HttpContext.RequestServices.GetRequiredService<IContextoAtual>();
        if (contexto.TenantId is null)
        {
            throw Erro.ClienteAtivoObrigatorio();
        }

        await next();
    }
}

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
