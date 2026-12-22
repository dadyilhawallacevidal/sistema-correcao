using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Web;

namespace SistemaCorrecao.Avaliacoes.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1")]
public sealed class DocumentosController(IDocumentoService documentos, IArmazenamentoArquivos armazenamento) : ControllerBase
{
    [HttpPost("simulados/{id}/documentos")]
    public async Task<IActionResult> Gerar(Guid id, GerarDocumentosRequest request, CancellationToken ct)
        => this.JobAceito(await documentos.SolicitarAsync(id, request, ct));

    [HttpGet("simulados/{id}/documentos")]
    public Task<IReadOnlyList<DocumentoResponse>> Listar(Guid id, CancellationToken ct) => documentos.ListarAsync(id, ct);

    [HttpGet("documentos/{id}/conteudo")]
    public async Task<IActionResult> Baixar(Guid id, CancellationToken ct)
    {
        var download = await documentos.BaixarAsync(id, ct);
        return this.ArquivoPrivado(download.Arquivo, download.Nome);
    }

    [HttpGet("simulados/{id}/documentos/zip")]
    public async Task<IActionResult> Zip(Guid id, [FromQuery] string? tipo, CancellationToken ct)
        => new ZipEmFluxo(await documentos.MontarZipAsync(id, tipo, ct), armazenamento);
}
