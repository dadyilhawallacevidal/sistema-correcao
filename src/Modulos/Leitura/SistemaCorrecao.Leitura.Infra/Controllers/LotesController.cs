using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Leitura.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/lotes")]
public sealed class LotesController(ILoteService lotes, IOptions<LimitesDeEnvio> limites) : ControllerBase
{
    /// <summary>Folga sobre o total aceito, para as fronteiras e os campos do multipart.</summary>
    private const long TamanhoDaRequisicao = 220L * 1024 * 1024;

    [HttpPost]
    [SemBindingDeFormulario]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TamanhoDaRequisicao)]
    public async Task<ActionResult<LoteEnviado>> Enviar(CancellationToken ct)
    {
        var maximos = limites.Value;
        await using var formulario = await LeitorDeFormulario.LerAsync(
            Request,
            new LimitesDeUpload(
                "arquivos",
                maximos.TamanhoMaximoPorArquivo,
                maximos.TamanhoMaximoTotal,
                maximos.ArquivosMaximos,
                ToleraArquivoGrande: true),
            ct);

        Guid? simulado = null;
        if (formulario.Campo("simuladoId") is { } texto)
        {
            simulado = Guid.TryParse(texto, out var id)
                ? id
                : throw Erro.Validacao("simuladoId", "Identificador inválido.");
        }

        var enviado = await lotes.EnviarAsync(
            new NovoEnvio(
                simulado,
                formulario.Campo("descricao"),
                [.. formulario.Arquivos.Select(a => new ArquivoDoEnvio(a.Nome, a.Tamanho, a.Excedido, a.Abrir))]),
            ct);

        return Accepted($"/api/v1/jobs/{enviado.JobId}", enviado);
    }

    [HttpGet]
    public Task<ResultadoPaginado<LoteItem>> Listar([FromQuery] FiltroDeLotesRequest filtro, CancellationToken ct)
        => lotes.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<LoteDetalhe> Obter(Guid id, CancellationToken ct) => lotes.ObterAsync(id, ct);

    [HttpPost("{id}/reprocessar")]
    public async Task<ActionResult<LoteReprocessado>> Reprocessar(
        Guid id, ReprocessarLoteRequest request, CancellationToken ct)
    {
        var reprocessado = await lotes.ReprocessarAsync(id, request, ct);
        return Accepted($"/api/v1/jobs/{reprocessado.JobId}", reprocessado);
    }
}
