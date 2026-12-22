using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Jobs.Contracts;

namespace SistemaCorrecao.Jobs.Infra;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/jobs")]
public sealed class JobsController(IJobService jobs) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<JobResponse>> Listar([FromQuery] FiltroJobsRequest filtro, CancellationToken ct)
        => jobs.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<JobResponse> Obter(Guid id, CancellationToken ct) => jobs.ObterAsync(id, ct);

    [HttpPost("{id}/reprocessar")]
    public async Task<IActionResult> Reprocessar(Guid id, CancellationToken ct)
    {
        var resultado = await jobs.ReprocessarAsync(id, ct);
        return Accepted($"/api/v1/jobs/{resultado.JobId}", resultado);
    }
}

/// <summary>
/// O painel <c>/hangfire</c> é aberto pelo navegador, que não manda o <c>Authorization</c>: esta rota troca
/// o token do AdminGeral por um cookie que só vale lá.
/// </summary>
[ApiController]
[Authorize(Policy = Politicas.AdminGeral)]
[Route("api/v1/jobs/painel")]
public sealed class PainelDeJobsController : ControllerBase
{
    [HttpPost]
    public IActionResult Abrir()
    {
        var autorizacao = Request.Headers.Authorization.ToString();
        if (!autorizacao.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            // Só o token do cabeçalho vira cookie.
            return Unauthorized();
        }

        Response.Cookies.Append(PainelDeJobs.Cookie, autorizacao["Bearer ".Length..].Trim(), new CookieOptions
        {
            HttpOnly = true,
            SameSite = SameSiteMode.Strict,
            Secure = Request.IsHttps,
            Path = PainelDeJobs.Caminho,
        });
        return NoContent();
    }
}
