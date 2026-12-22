namespace SistemaCorrecao.Compartilhado.Auditoria;

public static class TiposAuditoria
{
    public const string Login = "login";
    public const string LoginFalhou = "login-falhou";
    public const string TrocaCliente = "troca-cliente";
    public const string AcessoNegado = "acesso-negado";
    public const string RefreshReutilizado = "refresh-reutilizado";
    public const string Criacao = "criacao";
    public const string Desativacao = "desativacao";
    public const string Reativacao = "reativacao";
    public const string Alteracao = "alteracao";
    public const string Remocao = "remocao";
    public const string RedefinicaoSenha = "redefinicao-senha";
    public const string Reprocessamento = "reprocessamento";
}

public sealed record EventoAuditoria(
    string Tipo,
    long? UsuarioId = null,
    long? EmpresaId = null,
    long? ClienteId = null,
    string? Email = null,
    string? Detalhe = null);

/// <summary>Grava o evento imediatamente, fora da unidade de trabalho da requisição.</summary>
public interface IRegistroAuditoria
{
    Task RegistrarAsync(EventoAuditoria evento, CancellationToken ct);
}
