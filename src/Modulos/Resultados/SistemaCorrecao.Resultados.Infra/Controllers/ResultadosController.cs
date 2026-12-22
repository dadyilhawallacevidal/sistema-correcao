using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Infra.Controllers;

/// <summary>Resultados de um simulado (contrato do piloto, 3.5).</summary>
[ApiController]
[Authorize(Policy = Politicas.Leitor)]
[ExigeClienteAtivo]
[Route("api/v1/simulados/{id}")]
public sealed class ResultadosController(IResultadoService resultados, IExportacaoDeResultados exportacao) : ControllerBase
{
    [HttpGet("resultados.csv")]
    public async Task<IActionResult> Csv(Guid id, [FromQuery] FiltroEscopoRequest filtro, CancellationToken ct)
        => Arquivo(await exportacao.CsvAsync(id, filtro, ct));

    /// <summary>Mesmas colunas e filtros do CSV (HU-40).</summary>
    [HttpGet("resultados.xlsx")]
    public async Task<IActionResult> Xlsx(Guid id, [FromQuery] FiltroEscopoRequest filtro, CancellationToken ct)
        => Arquivo(await exportacao.XlsxAsync(id, filtro, ct));

    [HttpGet("resultados")]
    public Task<ResultadoPaginado<ResultadoAlunoResponse>> Listar(
        Guid id, [FromQuery] FiltroResultadosRequest filtro, CancellationToken ct)
        => resultados.ListarAsync(id, filtro, ct);

    [HttpGet("resultados/{alunoId}")]
    public Task<ResultadoDetalheResponse> Obter(Guid id, Guid alunoId, CancellationToken ct)
        => resultados.ObterAsync(id, alunoId, ct);

    [HttpGet("resumo")]
    public Task<ResumoSimuladoResponse> Resumo(Guid id, [FromQuery] FiltroEscopoRequest filtro, CancellationToken ct)
        => resultados.ResumirAsync(id, filtro, ct);

    [HttpGet("resumo/turmas")]
    public Task<ResultadoPaginado<ResumoTurmaResponse>> Turmas(
        Guid id, [FromQuery] FiltroResumoTurmasRequest filtro, CancellationToken ct)
        => resultados.ResumirTurmasAsync(id, filtro, ct);

    [HttpGet("resumo/unidades")]
    public Task<ResultadoPaginado<ResumoUnidadeResponse>> Unidades(
        Guid id, [FromQuery] FiltroResumoUnidadesRequest filtro, CancellationToken ct)
        => resultados.ResumirUnidadesAsync(id, filtro, ct);

    [HttpPost("recalcular")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<IActionResult> Recalcular(Guid id, CancellationToken ct)
        => this.JobAceito(await resultados.RecalcularAsync(id, ct));

    private FileContentResult Arquivo(ArquivoExportado arquivo)
        => this.ArquivoPrivado(arquivo.Conteudo, arquivo.TipoConteudo, arquivo.Nome);
}
