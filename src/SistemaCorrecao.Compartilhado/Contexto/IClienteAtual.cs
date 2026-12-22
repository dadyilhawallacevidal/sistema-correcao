namespace SistemaCorrecao.Compartilhado.Contexto;

public sealed record ClienteAtivo(Guid PublicId, string Slug);

/// <summary>Id público (vai nas chaves de arquivo) e slug do cliente ativo.</summary>
public interface IClienteAtual
{
    /// <summary>403 <c>cliente-ativo-obrigatorio</c> sem cliente no contexto.</summary>
    Task<ClienteAtivo> ObterAsync(CancellationToken ct);
}
