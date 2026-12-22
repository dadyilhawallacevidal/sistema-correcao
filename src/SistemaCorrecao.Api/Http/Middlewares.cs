using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.JsonWebTokens;
using Serilog.Context;
using SistemaCorrecao.Api.Seguranca;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Identidade.Application.Services;

namespace SistemaCorrecao.Api.Http;

/// <summary><c>X-Correlation-Id</c> em toda resposta e nos logs, e <c>nosniff</c>.</summary>
public sealed partial class CorrelacaoMiddleware(RequestDelegate proximo)
{
    public const string Cabecalho = "X-Correlation-Id";

    [GeneratedRegex(@"\A[A-Za-z0-9._-]{1,64}\z", RegexOptions.None, matchTimeoutMilliseconds: LimiteRegex.Milissegundos)]
    private static partial Regex IdAceito();

    public async Task InvokeAsync(HttpContext http)
    {
        var informado = http.Request.Headers[Cabecalho].ToString();
        var id = IdAceito().IsMatch(informado) ? informado : Guid.CreateVersion7().ToString("N");

        http.Response.OnStarting(() =>
        {
            http.Response.Headers[Cabecalho] = id;
            http.Response.Headers.XContentTypeOptions = "nosniff";
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", id))
        {
            await proximo(http);
        }
    }
}

/// <summary>
/// Depois da autenticação: confere a sessão no servidor, traduz o claim <c>cliente_id</c> em tenant
/// e barra quem ainda precisa trocar a senha.
/// </summary>
public sealed class ContextoMiddleware(RequestDelegate proximo)
{
    public async Task InvokeAsync(HttpContext http, CarregadorDeContexto carregador, ContextoAtual contexto)
    {
        var endpoint = http.GetEndpoint();
        // Toda rota exige login, com ou sem [Authorize], salvo [AllowAnonymous] (ver FallbackPolicy).
        var exigeLogin = endpoint is RouteEndpoint && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;

        if (exigeLogin && http.User.Identity?.IsAuthenticated == true)
        {
            var claims = LerClaims(http);
            var aceitaRevogada = endpoint!.Metadata.GetMetadata<PermiteSessaoRevogadaAttribute>() is not null;
            if (claims is null || !await carregador.CarregarAsync(claims, contexto, aceitaRevogada, http.RequestAborted))
            {
                await ProblemaHttp.EscreverAsync(http, Erro.NaoAutenticado());
                return;
            }

            if (http.User.HasClaim("troca_senha", "true")
                && endpoint.Metadata.GetMetadata<PermiteTrocaSenhaPendenteAttribute>() is null)
            {
                await ProblemaHttp.EscreverAsync(http, Erro.TrocaSenhaObrigatoria());
                return;
            }
        }

        await proximo(http);
    }

    private static ClaimsDaRequisicao? LerClaims(HttpContext http)
    {
        var jti = http.User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        if (jti is null || !Guid.TryParse(http.User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value, out var usuario))
        {
            return null;
        }

        return new ClaimsDaRequisicao(usuario, jti, Opcional(http, "cliente_id"), Opcional(http, "unidade_id"));
    }

    private static Guid? Opcional(HttpContext http, string claim)
        => Guid.TryParse(http.User.FindFirst(claim)?.Value, out var valor) ? valor : null;
}
