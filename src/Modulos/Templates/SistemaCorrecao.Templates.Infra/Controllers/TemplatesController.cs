using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/templates")]
public sealed class TemplatesController(
    ITemplateService templates, ICargaInicialService cargaInicial) : ControllerBase
{
    private const long TamanhoMaximoDoMaster = 20 * 1024 * 1024;
    private const long TamanhoMaximoDoEnvio = TamanhoMaximoDoMaster + (64 * 1024);

    [HttpGet]
    public async Task<ActionResult<ResultadoPaginado<TemplateResumoResponse>>> Listar(
        [FromQuery] FiltroTemplatesRequest filtro, CancellationToken ct)
        => Ok(await templates.ListarAsync(filtro, ct));

    [HttpGet("{id}")]
    public async Task<ActionResult<TemplateResponse>> Obter(Guid id, CancellationToken ct)
        => Ok(await templates.ObterAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<TemplateResponse>> Criar(SalvarTemplateRequest request, CancellationToken ct)
    {
        var criado = await templates.CriarAsync(request, ct);
        return CreatedAtAction(nameof(Obter), new { id = criado.Id }, criado);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<TemplateResponse>> Atualizar(
        Guid id, SalvarTemplateRequest request, CancellationToken ct)
        => Ok(await templates.AtualizarAsync(id, request, ct));

    [HttpPut("{id}/master")]
    [Authorize(Policy = Politicas.AdminCliente)]
    [SemBindingDeFormulario]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TamanhoMaximoDoEnvio)]
    public async Task<ActionResult<MasterResponse>> EnviarMaster(Guid id, CancellationToken ct)
    {
        await using var formulario = await LeitorDeFormulario.LerAsync(
            Request, new LimitesDeUpload("arquivo", TamanhoMaximoDoMaster, TamanhoMaximoDoEnvio, 1), ct);
        if (formulario.Arquivos is not [var enviado])
        {
            throw Erro.Validacao("arquivo", "Envie o master na parte \"arquivo\".");
        }

        await using var arquivo = enviado.Abrir();
        return Ok(await templates.EnviarMasterAsync(id, arquivo, ct));
    }

    [HttpGet("{id}/master")]
    public async Task<IActionResult> Master(Guid id, CancellationToken ct)
        => this.ArquivoPrivado(await templates.AbrirMasterAsync(id, ct));

    [HttpPost("{id}/ativar")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<SituacaoTemplateResponse>> Ativar(Guid id, CancellationToken ct)
        => Ok(await templates.AtivarAsync(id, ct));

    [HttpPost("{id}/arquivar")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<SituacaoTemplateResponse>> Arquivar(Guid id, CancellationToken ct)
        => Ok(await templates.ArquivarAsync(id, ct));

    [HttpPost("carga-inicial")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<CargaInicialResponse>> CargaInicial(
        CargaInicialRequest request, CancellationToken ct)
        => Ok(await cargaInicial.ImportarAsync(request, ct));
}
