using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Jobs.Domain;

namespace SistemaCorrecao.Jobs.Infra;

internal sealed class JobConfiguracao : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> b)
    {
        b.EhDeTenant("job");
        b.Property(j => j.Tipo).HasConversion<string>().HasMaxLength(30);
        b.Property(j => j.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(j => j.ReferenciaTipo).HasMaxLength(Job.ReferenciaTipoMaximo);
        b.Property(j => j.Erro).HasMaxLength(Job.ErroMaximo);
        b.Property(j => j.HangfireId).HasMaxLength(60);
        b.HasIndex(j => new { j.TenantId, j.CriadoEm });
        b.HasIndex(j => new { j.TenantId, j.ReferenciaId });
        b.HasIndex(j => new { j.TenantId, j.Estado });
    }
}

public sealed class JobRepositorio(AppDbContext db) : IJobRepositorio
{
    public Task<Job?> ObterAsync(Guid publicId, CancellationToken ct)
        => db.Set<Job>().AsNoTracking().FirstOrDefaultAsync(j => j.PublicId == publicId, ct);

    public async Task<Pagina<Job>> ListarAsync(Consulta consulta, FiltroJobs filtro, CancellationToken ct)
    {
        var query = db.Set<Job>().AsNoTracking();
        if (filtro.Tipo is { } tipo)
        {
            query = query.Where(j => j.Tipo == tipo);
        }

        if (filtro.Estado is { } estado)
        {
            query = query.Where(j => j.Estado == estado);
        }

        query = filtro.ReferenciaId is { } referencia
            ? query.Where(j => j.ReferenciaId == referencia)
            : query.Where(j => j.Tipo != TipoJob.LerCartao);

        if (filtro.CriadoPor is { } usuario)
        {
            query = query.Where(j => j.CriadoPor == usuario);
        }

        var total = await query.CountAsync(ct);
        var ordenada = consulta.Decrescente
            ? query.OrderByDescending(j => j.CriadoEm).ThenByDescending(j => j.Id)
            : query.OrderBy(j => j.CriadoEm).ThenBy(j => j.Id);
        var itens = await ordenada.Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<Job>(itens, total);
    }
}
