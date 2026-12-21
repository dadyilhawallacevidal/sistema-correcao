using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Compartilhado.Contexto;

public interface ITenantAtual
{
    /// <summary>Id interno do cliente ativo, vindo só do token; nulo = nenhum dado de cliente visível.</summary>
    long? TenantId { get; }
}

/// <summary>
/// Quem está fazendo a requisição. Preenchido no servidor a partir do token e do banco;
/// nunca a partir de rota ou corpo.
/// </summary>
public interface IContextoAtual : ITenantAtual
{
    UsuarioAtual Usuario { get; }

    bool Autenticado { get; }

    /// <summary>Unidade à qual o vínculo ativo restringe o usuário.</summary>
    long? UnidadeId { get; }
}

public sealed record UsuarioAtual(long Id, Guid PublicId, Perfil Perfil, long? EmpresaId, string Jti);

/// <summary>Implementação mutável, com escopo de requisição.</summary>
public sealed class ContextoAtual : IContextoAtual
{
    private UsuarioAtual? _usuario;

    public UsuarioAtual Usuario => _usuario ?? throw new InvalidOperationException("Requisição sem usuário autenticado.");

    public bool Autenticado => _usuario is not null;

    public long? TenantId { get; private set; }

    public long? UnidadeId { get; private set; }

    public void Definir(UsuarioAtual usuario, long? tenantId = null, long? unidadeId = null)
    {
        _usuario = usuario;
        TenantId = tenantId;
        UnidadeId = unidadeId;
    }
}
