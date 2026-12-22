using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;

namespace SistemaCorrecao.Avaliacoes.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/simulados/{id}/prova")]
public sealed class ProvasController(IProvaService provas) : ControllerBase
{
    [HttpGet]
    public Task<ProvaResponse> Obter(Guid id, CancellationToken ct) => provas.ObterAsync(id, ct);

    [HttpPut]
    public Task<ProvaResponse> Salvar(Guid id, SalvarProvaRequest request, CancellationToken ct)
        => provas.SalvarAsync(id, request, ct);

    /// <summary>200 quando não há o que recalcular; 202 com o job quando há.</summary>
    [HttpPatch("questoes/{numero}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<QuestaoAlteradaResponse>> AtualizarQuestao(
        Guid id, int numero, AtualizarQuestaoRequest request, CancellationToken ct)
    {
        var alterada = await provas.AtualizarQuestaoAsync(id, numero, request, ct);
        return alterada.JobId is { } jobId ? Accepted($"/api/v1/jobs/{jobId}", alterada) : Ok(alterada);
    }

    [HttpGet("historico")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public Task<ResultadoPaginado<HistoricoResponse>> Historico(
        Guid id, [FromQuery] FiltroHistoricoRequest filtro, CancellationToken ct)
        => provas.HistoricoAsync(id, filtro, ct);
}
