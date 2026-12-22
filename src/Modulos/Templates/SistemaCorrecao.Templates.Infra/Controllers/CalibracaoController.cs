using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/templates/{id}")]
public sealed class CalibracaoController(ICalibracaoService calibracao, IPosicaoService posicoes) : ControllerBase
{
    [HttpGet("calibracao")]
    public async Task<ActionResult<CalibracaoResponse>> Obter(Guid id, CancellationToken ct)
        => Ok(await calibracao.ObterAsync(id, ct));

    [HttpPut("calibracao")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<CalibracaoResponse>> Salvar(
        Guid id, SalvarCalibracaoRequest request, CancellationToken ct)
        => Ok(await calibracao.SalvarAsync(id, request, ct));

    [HttpPut("posicoes")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<PosicoesResponse>> SalvarPosicoes(
        Guid id, SalvarPosicoesRequest request, CancellationToken ct)
        => Ok(await posicoes.SalvarAsync(id, request, ct));
}
