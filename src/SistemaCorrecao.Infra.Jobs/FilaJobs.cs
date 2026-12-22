using System.Text.Json;
using Hangfire;
using Hangfire.States;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Jobs.Domain;

namespace SistemaCorrecao.Infra.Jobs;

public sealed class FilaJobs(
    AppDbContext db,
    IContextoAtual contexto,
    IBackgroundJobClient cliente,
    IOptions<OpcoesJobs> opcoes) : IFilaJobs
{
    public async Task<Guid> EnfileirarAsync<TParametros>(NovoJob<TParametros> job, CancellationToken ct)
        where TParametros : class
    {
        if (db.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException("Enfileire depois do commit: o servidor de jobs não enxerga a transação.");
        }

        var tenant = contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        var parametros = JsonSerializer.Serialize(job.Parametros, DefinicaoDeJob.Json);

        if (job.ReaproveitarNaFila)
        {
            var existente = await db.Set<Job>()
                .Where(j => j.Tipo == job.Tipo
                    && j.ReferenciaId == job.ReferenciaId
                    && j.Estado == EstadoJob.NaFila
                    && j.Parametros == parametros)
                .Select(j => (Guid?)j.PublicId)
                .FirstOrDefaultAsync(ct);
            if (existente is { } id)
            {
                return id;
            }
        }

        long? pai = job.PaiId is { } paiId
            ? await db.Set<Job>().Where(j => j.PublicId == paiId).Select(j => (long?)j.Id).SingleAsync(ct)
            : null;
        var novo = new Job(
            job.Tipo,
            job.ReferenciaTipo,
            job.ReferenciaId,
            parametros,
            contexto.Autenticado ? contexto.Usuario.Id : null,
            contexto.UnidadeId,
            pai);
        db.Set<Job>().Add(novo);
        await db.SaveChangesAsync(ct);

        await EntregarAsync(novo, tenant, ct);
        return novo.PublicId;
    }

    public async Task ReprocessarAsync(Guid jobId, CancellationToken ct)
    {
        var job = await db.Set<Job>().FirstOrDefaultAsync(j => j.PublicId == jobId, ct) ?? throw Erro.NaoEncontrado();
        if (!job.Reprocessavel)
        {
            throw Erro.EstadoInvalido("Não há nada a reprocessar neste job.");
        }

        job.Reiniciar();
        await db.SaveChangesAsync(ct);
        await EntregarAsync(job, job.TenantId, ct);
    }

    private async Task EntregarAsync(Job job, long tenant, CancellationToken ct)
    {
        var fila = opcoes.Value.Fila;
        var id = job.Id;
        job.Entregue(cliente.Create<ExecutorDeJob>(
            x => x.ExecutarAsync(fila, tenant, id, CancellationToken.None), new EnqueuedState(fila)));
        await db.SaveChangesAsync(ct);
    }
}
