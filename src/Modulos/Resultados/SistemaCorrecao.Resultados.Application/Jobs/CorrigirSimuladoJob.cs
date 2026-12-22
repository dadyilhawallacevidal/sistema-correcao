using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Jobs;

/// <summary>Só ids. <paramref name="AlunoId"/> nulo = o simulado inteiro.</summary>
public sealed record CorrigirSimuladoParametros(long SimuladoId, long? AlunoId);

public sealed class CorrigirSimuladoJob(IApuracaoDeResultados apuracao, IPedidoDeCorrecaoRepositorio pedidos)
    : IJobComFalha<CorrigirSimuladoParametros>
{
    public async Task ExecutarAsync(CorrigirSimuladoParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var feito = await apuracao.ApurarAsync(parametros.SimuladoId, parametros.AlunoId, ct);
        // Depois do commit: o progresso é gravado fora da transação do cálculo.
        await contexto.DefinirTotalAsync(feito.Total, ct);
        await contexto.AvancarAsync(feito.Total, feito.Falhas, ct);
    }

    /// <summary>Desistiu: o simulado deixa de aparecer como recalculando (o erro fica no job).</summary>
    public async Task AoFalharAsync(CorrigirSimuladoParametros parametros, IContextoJob contexto, CancellationToken ct)
        => await pedidos.MarcarAtendidosAsync(await pedidos.LerAsync(parametros.SimuladoId, parametros.AlunoId, ct), ct);
}
