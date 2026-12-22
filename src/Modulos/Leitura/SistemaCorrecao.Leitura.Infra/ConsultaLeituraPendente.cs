using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Leitura.Infra;

internal sealed class ConsultaLeituraPendente : IConsultaLeitura
{
    public Task<PendenciasDeLeitura> PendenciasAsync(long simuladoId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Leitura: implementar IConsultaLeitura.PendenciasAsync.");

    public Task<IReadOnlyDictionary<long, int>> CartoesLidosAsync(IReadOnlyCollection<long> simuladoIds, CancellationToken ct)
        => throw new NotImplementedException("Módulo Leitura: implementar IConsultaLeitura.int>> CartoesLidosAsync.");

    public Task<IReadOnlyList<CartaoValido>> CartoesValidosAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Leitura: implementar IConsultaLeitura.CartoesValidosAsync.");
}
