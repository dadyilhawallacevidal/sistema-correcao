using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Identidade.Domain;

namespace SistemaCorrecao.Infra.Dados;

public sealed class UnidadeDeTrabalho(AppDbContext db) : IUnidadeDeTrabalho
{
    public async Task SalvarAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw Erro.Conflito("O registro mudou desde a última leitura. Recarregue e tente de novo.");
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Duas requisições passaram juntas pela checagem de unicidade.
            throw Erro.Duplicado("Já existe um registro com esses dados.");
        }
    }

    public async Task<T> EmTransacaoAsync<T>(Func<Task<T>> operacao, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return await operacao();
        }

        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var resultado = await operacao();
        await transacao.CommitAsync(ct);
        return resultado;
    }
}

/// <summary>Usa um escopo próprio: o evento é gravado mesmo que a requisição falhe.</summary>
public sealed class RegistroAuditoria(IServiceScopeFactory escopos, TimeProvider relogio) : IRegistroAuditoria
{
    public async Task RegistrarAsync(EventoAuditoria evento, CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();

        db.Auditoria.Add(new AuditoriaEvento(
            evento.Tipo,
            evento.UsuarioId,
            evento.EmpresaId,
            evento.ClienteId,
            evento.Email,
            evento.Detalhe,
            relogio.GetUtcNow().UtcDateTime));

        await db.SaveChangesAsync(ct);
    }
}

/// <summary>Consulta simples usada pela prontidão; não expõe o motivo da falha.</summary>
public sealed class VerificadorDeBanco(AppDbContext db) : IVerificadorDeBanco
{
    public async Task<bool> EstaDisponivelAsync(CancellationToken ct)
    {
        try
        {
            await db.Database.ExecuteSqlRawAsync("SELECT 1", ct);
            return true;
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            return false;
        }
    }
}
