using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/templates/{id}/desenho")]
public sealed class DesenhoController(IDesenhoService desenhos, IImagensDoDesenhoService imagens) : ControllerBase
{
    /// <summary>A imagem mais a folga do envelope multipart, como no envio de master.</summary>
    private const int TamanhoMaximoDoEnvio = LimitesDeImagem.BytesMaximos + (64 * 1024);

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

    [HttpPost("importar-de-arquivo")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<DesenhoResponse>> ImportarDeArquivo(
        Guid id, ImportarDeArquivoRequest request, CancellationToken ct)
        => Ok(await desenhos.ImportarDeArquivoAsync(id, request, ct));

    [HttpGet("imagens")]
    public async Task<ActionResult<IReadOnlyList<ImagemDoDesenhoResponse>>> Imagens(Guid id, CancellationToken ct)
        => Ok(await imagens.ListarAsync(id, ct));

    [HttpPost("imagens")]
    [Authorize(Policy = Politicas.AdminCliente)]
    [SemBindingDeFormulario]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(TamanhoMaximoDoEnvio)]
    public async Task<ActionResult<ImagemDoDesenhoResponse>> EnviarImagem(Guid id, CancellationToken ct)
    {
        await using var formulario = await LeitorDeFormulario.LerAsync(
            Request, new LimitesDeUpload("arquivo", LimitesDeImagem.BytesMaximos, TamanhoMaximoDoEnvio, 1), ct);
        if (formulario.Arquivos is not [var enviado])
        {
            throw Erro.Validacao("arquivo", "Envie a imagem na parte \"arquivo\".");
        }

        await using var arquivo = enviado.Abrir();
        var imagem = await imagens.EnviarAsync(id, arquivo, ct);
        return CreatedAtAction(nameof(Imagem), new { id, imagemId = imagem.ImagemId }, imagem);
    }

    [HttpGet("imagens/{imagemId:guid}")]
    public async Task<IActionResult> Imagem(Guid id, Guid imagemId, CancellationToken ct)
        => this.ArquivoPrivado(await imagens.AbrirAsync(id, imagemId, ct));

    [HttpDelete("imagens/{imagemId:guid}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<IActionResult> ApagarImagem(Guid id, Guid imagemId, CancellationToken ct)
    {
        await imagens.ApagarAsync(id, imagemId, ct);
        return NoContent();
    }
}
