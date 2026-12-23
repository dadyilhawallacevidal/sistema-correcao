using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/templates/{id}/desenho")]
public sealed class DesenhoController(IDesenhoService desenhos) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DesenhoResponse>> Obter(Guid id, CancellationToken ct)
        => Ok(await desenhos.ObterAsync(id, ct));

    [HttpPut]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<DesenhoResponse>> Salvar(Guid id, SalvarDesenhoRequest request, CancellationToken ct)
        => Ok(await desenhos.SalvarAsync(id, request, ct));

    [HttpGet("previa")]
    public async Task<IActionResult> Previa(Guid id, CancellationToken ct)
        => this.ArquivoPrivado(await desenhos.PreviaAsync(id, ct));

    [HttpPost("renderizar")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<ExtracaoAceitaResponse>> Renderizar(
        Guid id, RenderizarDesenhoRequest request, CancellationToken ct)
    {
        var aceita = await desenhos.RenderizarAsync(id, request, ct);
        return Accepted($"/api/v1/jobs/{aceita.JobId}", aceita);
    }

    [HttpPost("importar-de/{origemTemplateId}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<DesenhoResponse>> Importar(
        Guid id, Guid origemTemplateId, ImportarDesenhoRequest request, CancellationToken ct)
        => Ok(await desenhos.ImportarAsync(id, origemTemplateId, request, ct));
}
