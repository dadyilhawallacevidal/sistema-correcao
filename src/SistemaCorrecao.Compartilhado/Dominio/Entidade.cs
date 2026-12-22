namespace SistemaCorrecao.Compartilhado.Dominio;

public interface IAuditavel
{
    DateTime CriadoEm { get; }

    DateTime AtualizadoEm { get; }
}

/// <summary>Dado de cliente: o filtro global e o interceptor de gravação usam esta coluna.</summary>
public interface IDeTenant
{
    long TenantId { get; }
}

/// <summary>Base das entidades expostas: id interno (long) e id público (Guid v7).</summary>
public abstract class Entidade : IAuditavel
{
    public long Id { get; private set; }

    public Guid PublicId { get; private set; } = Guid.CreateVersion7();

    public DateTime CriadoEm { get; private set; }

    public DateTime AtualizadoEm { get; private set; }
}

/// <summary>
/// Base das entidades de negócio de um cliente: filtro global, proteção na gravação e auditoria já valem.
/// O <c>tenant_id</c> é preenchido pelo interceptor a partir do contexto.
/// </summary>
public abstract class EntidadeDeTenant : Entidade, IDeTenant
{
    protected EntidadeDeTenant()
    {
    }

    protected EntidadeDeTenant(long tenantId) => TenantId = tenantId;

    public long TenantId { get; private set; }
}
