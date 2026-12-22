using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Leitura.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/revisao")]
public sealed class RevisaoController(IRevisaoService revisao) : ControllerBase
{
    [HttpGet("proximo")]
    public async Task<ActionResult<ProximoDaRevisao>> Proximo(
        [FromQuery] FiltroDeRevisaoRequest filtro, CancellationToken ct)
        => await revisao.ProximoAsync(filtro, ct) is { } proximo ? proximo : NoContent();
}

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/alertas")]
public sealed class AlertasController(IAlertaService alertas) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<AlertaItem>> Listar([FromQuery] FiltroDeAlertasRequest filtro, CancellationToken ct)
        => alertas.ListarAsync(filtro, ct);

    [HttpGet("resumo")]
    public Task<ResumoDeAlertas> Resumo([FromQuery] FiltroDoResumoRequest filtro, CancellationToken ct)
        => alertas.ResumoAsync(filtro, ct);
}
