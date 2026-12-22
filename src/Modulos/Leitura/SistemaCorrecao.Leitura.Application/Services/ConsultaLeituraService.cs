using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Services;

/// <summary>A porta que avaliações e resultados consomem.</summary>
public sealed class ConsultaLeituraService(
    ILoteRepositorio lotes, ICartaoRepositorio cartoes, IAlertaRepositorio alertas) : IConsultaLeitura
{
    public async Task<PendenciasDeLeitura> PendenciasAsync(long simuladoId, long? unidadeId, CancellationToken ct)
    {
        var doSimulado = new FiltroDeCartoes(SimuladoId: simuladoId, UnidadeDoUsuario: unidadeId);
        var abertos = await alertas.ContarAbertosAsync(doSimulado, ct);

        return new PendenciasDeLeitura(
            await cartoes.ContarAsync(doSimulado with { Estado = EstadoCartao.RequerRevisao }, ct),
            abertos.Values.Sum(),
            await cartoes.ContarAsync(doSimulado with { Estado = EstadoCartao.Erro }, ct));
    }

    public async Task<bool> LeituraEmAndamentoAsync(long simuladoId, CancellationToken ct)
        => await lotes.HaNaFilaAsync(simuladoId, ct) || await cartoes.HaAguardandoLeituraAsync(simuladoId, ct);

    public Task<IReadOnlyDictionary<long, int>> CartoesLidosAsync(
        IReadOnlyCollection<long> simuladoIds, long? unidadeId, CancellationToken ct)
        => cartoes.ContarLidosAsync(simuladoIds, unidadeId, ct);

    public async Task<IReadOnlyList<CartaoValido>> CartoesValidosAsync(
        long simuladoId, long? alunoId, CancellationToken ct)
    {
        var validos = await cartoes.ValidosAsync(simuladoId, alunoId, ct);
        var ids = validos.Select(c => c.Id).ToList();
        var respostas = (await cartoes.RespostasAsync(ids, ct)).ToLookup(r => r.CartaoId);
        var flags = (await cartoes.FlagsAsync(ids, ct)).ToLookup(f => f.CartaoId);

        return
        [
            .. validos.Select(c => new CartaoValido(
                c.Id,
                c.PublicId,
                c.AlunoValidoId!.Value,
                c.Estado,
                [.. respostas[c.Id].OrderBy(r => r.Numero).Select(r => new RespostaRef(
                    r.Numero,
                    r.Resposta,
                    r.Letra,
                    r.Origem == OrigemDaResposta.Revisao ? OrigemRef.Revisada : OrigemRef.Motor))],
                [.. flags[c.Id].OrderBy(f => f.Nome, StringComparer.Ordinal).Select(f => new FlagRef(f.Nome, f.Marcada))])),
        ];
    }
}
