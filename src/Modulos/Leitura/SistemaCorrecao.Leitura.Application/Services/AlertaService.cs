using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Services;

/// <summary>Alertas com o que a tela mostra junto: cartão, unidade e o cartão que continua valendo.</summary>
public sealed class AlertaService(
    IAlertaRepositorio alertas,
    ICartaoRepositorio cartoes,
    ILoteRepositorio lotes,
    IReferenciasDaLeitura referencias,
    AcessoALeitura acesso) : IAlertaService
{
    public async Task<ResultadoPaginado<AlertaItem>> ListarAsync(FiltroDeAlertasRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var pagina = await alertas.ListarAsync(
            ConsultaHelper.Interpretar(filtro, "cartaoNumero"),
            new FiltroDeAlertas(
                await FiltroAsync(filtro.SimuladoId, filtro.UnidadeId, filtro.LoteId, ct),
                filtro.Tipo,
                filtro.Situacao ?? SituacaoAlerta.Aberto),
            ct);

        return new ResultadoPaginado<AlertaItem>(
            await MontarAsync(pagina.Itens, ct), pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<ResumoDeAlertas> ResumoAsync(FiltroDoResumoRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var cartoesDoFiltro = await FiltroAsync(filtro.SimuladoId, filtro.UnidadeId, filtro.LoteId, ct);
        var abertos = await alertas.ContarAbertosAsync(cartoesDoFiltro, ct);

        return new ResumoDeAlertas(
            await cartoes.ContarAsync(cartoesDoFiltro with { Estado = EstadoCartao.RequerRevisao }, ct),
            abertos.GetValueOrDefault(TipoAlerta.QrIlegivel),
            abertos.GetValueOrDefault(TipoAlerta.AlunoDesconhecido),
            abertos.GetValueOrDefault(TipoAlerta.Duplicado),
            abertos.GetValueOrDefault(TipoAlerta.TemplateIncompativel),
            await cartoes.ContarAsync(cartoesDoFiltro with { Estado = EstadoCartao.Erro }, ct));
    }

    public async Task<IReadOnlyList<AlertaItem>> MontarAsync(
        IReadOnlyList<AlertaDeCartao> itens, CancellationToken ct)
    {
        var unidades = await referencias.NomesDeUnidadesAsync(
            [.. itens.Select(i => i.Cartao.UnidadeId).OfType<long>().Distinct()], ct);
        var validos = (await cartoes.PorIdAsync(
                [.. itens.Select(i => i.Alerta.CartaoValidoId).OfType<long>().Distinct()], ct))
            .ToDictionary(c => c.Id, c => c.PublicId);

        return
        [
            .. itens.Select(i => i.Alerta.ToItem(
                i.Cartao,
                i.Cartao.UnidadeId is { } u ? unidades.GetValueOrDefault(u) : null,
                i.Alerta.CartaoValidoId is { } v && validos.TryGetValue(v, out var publico) ? publico : null)),
        ];
    }

    private async Task<FiltroDeCartoes> FiltroAsync(
        Guid? simuladoId, Guid? unidadeId, Guid? loteId, CancellationToken ct)
        => new(
            LoteId: loteId is { } lote
                ? (await lotes.ObterAsync(lote, null, null, ct))?.Id ?? AcessoALeitura.Nenhum
                : null,
            SimuladoId: await acesso.FiltroDeSimuladoAsync(simuladoId, ct),
            UnidadeId: await acesso.FiltroDeUnidadeAsync(unidadeId, ct),
            UnidadeDoUsuario: acesso.Unidade);
}
