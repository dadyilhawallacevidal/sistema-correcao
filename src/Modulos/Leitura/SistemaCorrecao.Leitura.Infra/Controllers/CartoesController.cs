using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Leitura.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/cartoes")]
public sealed class CartoesController(
    ICartaoService cartoes, IRevisaoService revisao, IAcaoDeCartaoService acoes) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<CartaoItem>> Listar([FromQuery] FiltroDeCartoesRequest filtro, CancellationToken ct)
        => cartoes.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<CartaoDetalhe> Obter(Guid id, CancellationToken ct) => cartoes.ObterAsync(id, ct);

    [HttpGet("{id}/imagem")]
    public async Task<IActionResult> Imagem(Guid id, CancellationToken ct, [FromQuery] TipoDeImagem tipo = TipoDeImagem.Alinhada)
    {
        if (!Enum.IsDefined(tipo))
        {
            throw Erro.Validacao("tipo", "Use alinhada ou original.");
        }

        return Png(await cartoes.ImagemAsync(id, tipo, ct));
    }

    [HttpGet("{id}/questoes/{numero}/recorte")]
    public async Task<IActionResult> Recorte(Guid id, int numero, CancellationToken ct)
        => Png(await cartoes.RecorteAsync(id, numero, ct));

    [HttpPut("{id}/questoes/{numero}/decisao")]
    public Task<DecisaoResposta> Decidir(Guid id, int numero, DecisaoRequest request, CancellationToken ct)
        => revisao.DecidirAsync(id, numero, request, ct);

    [HttpPut("{id}/flags")]
    public Task<FlagsResposta> Flags(Guid id, FlagsRequest request, CancellationToken ct)
        => revisao.DecidirFlagsAsync(id, request, ct);

    [HttpPost("{id}/confirmar")]
    public async Task<ActionResult<CartaoAceito>> Confirmar(Guid id, VersaoRequest request, CancellationToken ct)
        => Aceito(await revisao.ConfirmarAsync(id, request, ct));

    [HttpPost("{id}/identificar")]
    public async Task<ActionResult<CartaoAceito>> Identificar(Guid id, IdentificarRequest request, CancellationToken ct)
        => Aceito(await acoes.IdentificarAsync(id, request, ct));

    [HttpPost("{id}/descartar")]
    public Task<CartaoDescartado> Descartar(Guid id, DescartarRequest request, CancellationToken ct)
        => acoes.DescartarAsync(id, request, ct);

    [HttpPost("{id}/tornar-valido")]
    public async Task<ActionResult<TornarValidoResposta>> TornarValido(Guid id, VersaoRequest request, CancellationToken ct)
    {
        var resposta = await acoes.TornarValidoAsync(id, request, ct);
        return Accepted(Local(resposta.JobId), resposta);
    }

    [HttpPost("{id}/reprocessar")]
    public async Task<ActionResult<CartaoReprocessado>> Reprocessar(
        Guid id, ReprocessarCartaoRequest request, CancellationToken ct)
    {
        var resposta = await acoes.ReprocessarAsync(id, request, ct);
        return Accepted(Local(resposta.JobId), resposta);
    }

    private AcceptedResult Aceito(CartaoAceito resposta) => Accepted(Local(resposta.JobId), resposta);

    private static string? Local(Guid? jobId) => jobId is { } id ? $"/api/v1/jobs/{id}" : null;

    private FileContentResult Png(ImagemDeCartao imagem)
        => this.ArquivoPrivado(imagem.Png, "image/png");
}
