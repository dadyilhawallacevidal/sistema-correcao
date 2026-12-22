using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Infra.Dados;

/// <summary>Preenche tenant e auditoria e recusa gravar linha de outro tenant.</summary>
public sealed class InterceptorTenantEAuditoria(ITenantAtual tenant, TimeProvider relogio) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        Aplicar(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        Aplicar(eventData.Context);
        return ValueTask.FromResult(result);
    }

    private void Aplicar(DbContext? contexto)
    {
        if (contexto is null)
        {
            return;
        }

        var agora = relogio.GetUtcNow().UtcDateTime;

        foreach (var entrada in contexto.ChangeTracker.Entries())
        {
            if (entrada.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
            {
                continue;
            }

            if (entrada.Entity is IDeTenant)
            {
                ProtegerTenant(entrada);
            }

            if (entrada.Entity is IAuditavel && entrada.State != EntityState.Deleted)
            {
                if (entrada.State == EntityState.Added)
                {
                    entrada.Property(nameof(IAuditavel.CriadoEm)).CurrentValue = agora;
                }

                entrada.Property(nameof(IAuditavel.AtualizadoEm)).CurrentValue = agora;
            }
        }
    }

    private void ProtegerTenant(EntityEntry entrada)
    {
        var atual = tenant.TenantId
            ?? throw new InvalidOperationException("Gravação de dado de cliente sem tenant ativo.");
        var coluna = entrada.Property(nameof(IDeTenant.TenantId));

        if (entrada.State == EntityState.Added)
        {
            // Não informado é zero; numa chave composta (tenant_id, id) o EF o troca por um temporário.
            if (coluna.IsTemporary || (long)coluna.CurrentValue! == 0)
            {
                coluna.CurrentValue = atual;
                coluna.IsTemporary = false;
            }
        }
        else if ((long)coluna.OriginalValue! != atual)
        {
            throw new InvalidOperationException("Gravação em linha de outro tenant recusada.");
        }

        if ((long)coluna.CurrentValue! != atual)
        {
            throw new InvalidOperationException("Gravação em linha de outro tenant recusada.");
        }
    }
}
