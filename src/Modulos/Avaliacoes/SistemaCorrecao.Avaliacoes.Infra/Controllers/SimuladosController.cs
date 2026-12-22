using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;

namespace SistemaCorrecao.Avaliacoes.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Leitor)]
[ExigeClienteAtivo]
[Route("api/v1/simulados")]
public sealed class SimuladosController(ISimuladoService simulados) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<SimuladoItemResponse>> Listar([FromQuery] FiltroSimuladosRequest filtro, CancellationToken ct)
        => simulados.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<SimuladoResponse> Obter(Guid id, CancellationToken ct) => simulados.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<SimuladoCriadoResponse>> Criar(SalvarSimuladoRequest request, CancellationToken ct)
    {
        var criado = await simulados.CriarAsync(request, ct);
        return Created($"/api/v1/simulados/{criado.Id}", criado);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public Task<SimuladoResponse> Atualizar(Guid id, SalvarSimuladoRequest request, CancellationToken ct)
        => simulados.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        await simulados.ExcluirAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id}/transicoes")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public Task<SituacaoResponse> Transicionar(Guid id, TransicaoRequest request, CancellationToken ct)
        => simulados.TransicionarAsync(id, request, ct);
}
