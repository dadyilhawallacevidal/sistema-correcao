namespace SistemaCorrecao.Compartilhado.Persistencia;

public interface IUnidadeDeTrabalho
{
    Task SalvarAsync(CancellationToken ct);

    /// <summary>Executa a operação em uma transação: falhou uma parte, nada é gravado.</summary>
    Task<T> EmTransacaoAsync<T>(Func<Task<T>> operacao, CancellationToken ct);
}

/// <summary>Nomes das sequências por cliente.</summary>
public static class Sequencias
{
    public const string Unidade = "unidade";
    public const string Turma = "turma";
    public const string Simulado = "simulado";
}

/// <summary>Numeração sequencial por cliente (o <c>codigo</c> que vai no QR).</summary>
public interface ISequenciaTenant
{
    /// <summary>Reserva o próximo número do cliente ativo, começando em 1. Não repete; pode deixar buracos.</summary>
    Task<int> ProximoAsync(string nome, CancellationToken ct);
}

public interface IVerificadorDeBanco
{
    Task<bool> EstaDisponivelAsync(CancellationToken ct);
}
