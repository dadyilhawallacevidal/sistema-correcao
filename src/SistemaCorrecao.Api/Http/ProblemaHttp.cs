using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Api.Http;

/// <summary>Único ponto que escreve erros (ProblemDetails, contrato 1.4).</summary>
public static class ProblemaHttp
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task EscreverAsync(HttpContext http, ErroAplicacaoException erro)
    {
        if (erro.Status == StatusCodes.Status403Forbidden)
        {
            await AuditarNegacaoAsync(http, erro.Codigo);
        }

        var problema = new ProblemDetails
        {
            Type = $"urn:sc:problema:{erro.Codigo}",
            Title = erro.Titulo,
            Status = erro.Status,
            Detail = erro.Detalhe,
            Instance = http.Request.Path,
        };
        problema.Extensions["codigo"] = erro.Codigo;
        problema.Extensions["traceId"] = Activity.Current?.Id ?? http.TraceIdentifier;
        if (erro.Errors is not null)
        {
            problema.Extensions["errors"] = erro.Errors;
        }

        if (erro.TentarNovamenteEm is { } espera)
        {
            http.Response.Headers.RetryAfter =
                ((int)Math.Ceiling(espera.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        http.Response.StatusCode = erro.Status;
        await http.Response.WriteAsJsonAsync(problema, Json, "application/problem+json", http.RequestAborted);
    }

    private static async Task AuditarNegacaoAsync(HttpContext http, string codigo)
    {
        var contexto = http.RequestServices.GetRequiredService<IContextoAtual>();
        if (!contexto.Autenticado)
        {
            return;
        }

        try
        {
            await http.RequestServices.GetRequiredService<IRegistroAuditoria>().RegistrarAsync(
                new EventoAuditoria(
                    TiposAuditoria.AcessoNegado,
                    contexto.Usuario.Id,
                    contexto.Usuario.EmpresaId,
                    contexto.TenantId,
                    Detalhe: $"{codigo}: {http.Request.Method} {http.Request.Path}"),
                CancellationToken.None);
        }
        catch (Exception erro)
        {
            // A resposta 403 não pode virar 500 porque a auditoria falhou.
            http.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger(typeof(ProblemaHttp))
                .LogError(erro, "Falha ao auditar acesso negado.");
        }
    }
}

public sealed class TratadorDeExcecoes(ILogger<TratadorDeExcecoes> log) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var erro = exception switch
        {
            ErroAplicacaoException previsto => previsto,
            BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge } => Erro.ArquivoGrande(),
            BadHttpRequestException => Erro.RequisicaoInvalida("A requisição está mal formada."),
            _ => null,
        };

        if (erro is null)
        {
            log.LogError(exception, "Erro não tratado em {Metodo} {Caminho}", httpContext.Request.Method, httpContext.Request.Path);
            erro = Erro.Interno();
        }

        await ProblemaHttp.EscreverAsync(httpContext, erro);
        return true;
    }
}
