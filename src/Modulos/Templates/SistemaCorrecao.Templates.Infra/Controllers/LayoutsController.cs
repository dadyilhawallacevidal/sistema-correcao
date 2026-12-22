using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/templates/{id}/layouts")]
public sealed class LayoutsController(ILayoutService layouts) : ControllerBase
{
    [HttpPost]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<ExtracaoAceitaResponse>> Extrair(
        Guid id, ExtrairLayoutRequest request, CancellationToken ct)
    {
        var aceita = await layouts.ExtrairAsync(id, request, ct);
        return Accepted($"/api/v1/jobs/{aceita.JobId}", aceita);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LayoutResumoResponse>>> Listar(Guid id, CancellationToken ct)
        => Ok(await layouts.ListarAsync(id, ct));

    [HttpGet("{versao:int}")]
    public async Task<ActionResult<LayoutResponse>> Obter(Guid id, int versao, CancellationToken ct)
        => Ok(await layouts.ObterAsync(id, versao, ct));

    [HttpGet("{versao:int}/previa")]
    public async Task<IActionResult> Previa(Guid id, int versao, CancellationToken ct)
        => this.ArquivoPrivado(await layouts.PreviaAsync(id, versao, ct));

    [HttpPost("{versao:int}/publicar")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<PublicacaoResponse>> Publicar(Guid id, int versao, CancellationToken ct)
        => Ok(await layouts.PublicarAsync(id, versao, ct));

    [HttpPost("{versao:int}/arquivar")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<ArquivamentoLayoutResponse>> Arquivar(Guid id, int versao, CancellationToken ct)
        => Ok(await layouts.ArquivarAsync(id, versao, ct));
}
