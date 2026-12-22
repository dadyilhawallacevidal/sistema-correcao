using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Infra;

internal sealed class CorrecaoPendente : ICorrecao
{
    public Task<Guid> SolicitarAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Resultados: implementar ICorrecao.SolicitarAsync.");
}
