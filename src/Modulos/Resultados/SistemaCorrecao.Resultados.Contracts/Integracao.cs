namespace SistemaCorrecao.Resultados.Contracts;

/// <summary>Pedido de correção, feito por quem mudou o que entra na nota (contrato, 5.6).</summary>
public interface ICorrecao
{
    /// <summary>
    /// Enfileira o <c>CorrigirSimulado</c> (reaproveitando o que ainda está na fila) e devolve o job.
    /// <paramref name="alunoId"/> nulo = o simulado inteiro. Chame depois de salvar, fora de transação.
    /// </summary>
    Task<Guid> SolicitarAsync(long simuladoId, long? alunoId, CancellationToken ct);
}
