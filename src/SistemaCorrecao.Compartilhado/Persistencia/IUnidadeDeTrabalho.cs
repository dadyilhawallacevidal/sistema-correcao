namespace SistemaCorrecao.Compartilhado.Persistencia;

public interface IUnidadeDeTrabalho
{
    Task SalvarAsync(CancellationToken ct);

    /// <summary>Executa a operação em uma transação: falhou uma parte, nada é gravado.</summary>
    Task<T> EmTransacaoAsync<T>(Func<Task<T>> operacao, CancellationToken ct);
}

public interface IVerificadorDeBanco
{
    Task<bool> EstaDisponivelAsync(CancellationToken ct);
}
