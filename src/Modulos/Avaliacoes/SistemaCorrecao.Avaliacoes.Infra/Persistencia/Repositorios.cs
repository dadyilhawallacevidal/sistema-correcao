using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Dados.Consultas;

namespace SistemaCorrecao.Avaliacoes.Infra.Persistencia;

public sealed class SimuladoRepositorio(AppDbContext db) : ISimuladoRepositorio
{
    private IQueryable<Simulado> ComTurmas => db.Set<Simulado>().Include(s => s.Turmas);

    public Task<Simulado?> ObterAsync(Guid publicId, CancellationToken ct)
        => ComTurmas.FirstOrDefaultAsync(s => s.PublicId == publicId, ct);

    public Task<Simulado?> ObterPorIdAsync(long id, CancellationToken ct)
        => ComTurmas.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<Simulado?> ObterPorCodigoAsync(int codigo, CancellationToken ct)
        => ComTurmas.AsNoTracking().FirstOrDefaultAsync(s => s.Codigo == codigo, ct);

    public async Task<IReadOnlyList<Simulado>> ListarPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => await ComTurmas.AsNoTracking().Where(s => ids.Contains(s.Id)).ToListAsync(ct);

    public async Task<Pagina<Simulado>> ListarAsync(Consulta consulta, FiltroDeSimulados filtro, CancellationToken ct)
    {
        var query = db.Set<Simulado>().AsNoTracking().Where(s => s.Ativo == filtro.Ativo);
        if (filtro.AnoLetivo is { } ano)
        {
            query = query.Where(s => s.AnoLetivo == ano);
        }

        if (filtro.Situacao is { } situacao)
        {
            query = query.Where(s => s.Situacao == situacao);
        }

        if (filtro.UnidadeId is { } unidade)
        {
            query = query.Where(s => s.Turmas.Any(t => t.UnidadeId == unidade));
        }

        if (consulta.Busca is { } busca)
        {
            query = query.Buscar(busca, s => s.Nome, s => s.Codigo.ToString());
        }

        var total = await query.CountAsync(ct);
        var itens = await Ordenar(query, consulta)
            .Skip(consulta.Pular)
            .Take(consulta.Pegar)
            .Include(s => s.Turmas)
            .ToListAsync(ct);

        return new Pagina<Simulado>(itens, total);
    }

    public void Adicionar(Simulado simulado) => db.Set<Simulado>().Add(simulado);

    private static IQueryable<Simulado> Ordenar(IQueryable<Simulado> query, Consulta consulta)
    {
        IOrderedQueryable<Simulado> Por<TChave>(Expression<Func<Simulado, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo switch
        {
            "nome" => Por(s => s.Nome),
            "criadoEm" => Por(s => s.CriadoEm),
            _ => Por(s => s.PeriodoInicio),
        };

        return ordenada.ThenBy(s => s.Id);
    }
}

public sealed class ProvaRepositorio(AppDbContext db, TimeProvider relogio) : IProvaRepositorio
{
    public Task<Prova?> ObterDoSimuladoAsync(long simuladoId, CancellationToken ct)
        => db.Set<Prova>().Include(p => p.Questoes).FirstOrDefaultAsync(p => p.SimuladoId == simuladoId, ct);

    public async Task<IReadOnlyDictionary<long, int>> QuantidadeDeQuestoesAsync(
        IReadOnlyCollection<long> simuladoIds, CancellationToken ct)
        => await db.Set<Prova>()
            .Where(p => simuladoIds.Contains(p.SimuladoId))
            .ToDictionaryAsync(p => p.SimuladoId, p => p.QtdQuestoes, ct);

    public Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct)
        => db.Set<Prova>().AnyAsync(
            p => p.TemplateId == templateId && db.Set<Simulado>().Any(s => s.Id == p.SimuladoId && s.Ativo), ct);

    public async Task<long?> FixarLayoutAsync(long simuladoId, long layoutVersaoId, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        // Atômico: gerações e leituras paralelas fixam uma única versão (RN-34).
        await db.Set<Prova>()
            .Where(p => p.SimuladoId == simuladoId && p.LayoutVersaoId == null)
            .ExecuteUpdateAsync(
                s => s.SetProperty(p => p.LayoutVersaoId, layoutVersaoId).SetProperty(p => p.AtualizadoEm, agora), ct);

        return await db.Set<Prova>()
            .Where(p => p.SimuladoId == simuladoId)
            .Select(p => p.LayoutVersaoId)
            .FirstOrDefaultAsync(ct);
    }

    public Task ConcluirRecalculoAsync(long simuladoId, int revisao, CancellationToken ct)
        => db.Set<Prova>()
            .Where(p => p.SimuladoId == simuladoId && p.Revisao == revisao && p.RecalculoPendente)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.RecalculoPendente, false), ct);

    public async Task<Pagina<ProvaQuestaoHistorico>> ListarHistoricoAsync(long provaId, Consulta consulta, CancellationToken ct)
    {
        var query = db.Set<ProvaQuestaoHistorico>().AsNoTracking().Where(h => h.ProvaId == provaId);
        var total = await query.CountAsync(ct);
        var ordenada = consulta.Decrescente
            ? query.OrderByDescending(h => h.Em).ThenByDescending(h => h.Id)
            : query.OrderBy(h => h.Em).ThenBy(h => h.Id);
        var itens = await ordenada.Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<ProvaQuestaoHistorico>(itens, total);
    }

    public void Adicionar(Prova prova) => db.Set<Prova>().Add(prova);

    public void Adicionar(IEnumerable<ProvaQuestaoHistorico> historico) => db.Set<ProvaQuestaoHistorico>().AddRange(historico);
}

public sealed class ParticipanteRepositorio(AppDbContext db) : IParticipanteRepositorio
{
    public async Task<IReadOnlyList<SimuladoParticipante>> ListarAsync(long simuladoId, CancellationToken ct)
        => await db.Set<SimuladoParticipante>()
            .Where(p => p.SimuladoId == simuladoId)
            .OrderBy(p => p.Id)
            .ToListAsync(ct);

    public Task<SimuladoParticipante?> ObterAsync(long simuladoId, long alunoId, CancellationToken ct)
        => db.Set<SimuladoParticipante>()
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.SimuladoId == simuladoId && p.AlunoId == alunoId, ct);

    public async Task<IReadOnlyList<ContagemPorTurma>> ContarPorTurmaAsync(
        IReadOnlyCollection<long> simuladoIds, long? unidadeId, CancellationToken ct)
    {
        var query = db.Set<SimuladoParticipante>().Where(p => simuladoIds.Contains(p.SimuladoId));
        if (unidadeId is { } unidade)
        {
            query = query.Where(p => p.UnidadeId == unidade);
        }

        var contagens = await query
            .GroupBy(p => new { p.SimuladoId, p.TurmaId })
            .Select(g => new { g.Key.SimuladoId, g.Key.TurmaId, Quantidade = g.Count() })
            .ToListAsync(ct);

        return [.. contagens.Select(c => new ContagemPorTurma(c.SimuladoId, c.TurmaId, c.Quantidade))];
    }

    public async Task<SimuladoParticipante> ObterOuGravarAsync(SimuladoParticipante novo, CancellationToken ct)
    {
        var existentes = db.Set<SimuladoParticipante>()
            .AsNoTracking()
            .Where(p => p.SimuladoId == novo.SimuladoId && p.AlunoId == novo.AlunoId);
        if (await existentes.FirstOrDefaultAsync(ct) is { } existente)
        {
            return existente;
        }

        var entrada = db.Set<SimuladoParticipante>().Add(novo);
        try
        {
            await db.SaveChangesAsync(ct);
            return novo;
        }
        catch (DbUpdateException erro) when (erro.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Outra leitura incluiu o mesmo aluno entre a consulta e a gravação.
            entrada.State = EntityState.Detached;
            return await existentes.SingleAsync(ct);
        }
    }

    public void Adicionar(SimuladoParticipante participante) => db.Set<SimuladoParticipante>().Add(participante);

    public void Remover(SimuladoParticipante participante) => db.Set<SimuladoParticipante>().Remove(participante);
}

public sealed class DocumentoRepositorio(AppDbContext db) : IDocumentoRepositorio
{
    public async Task<IReadOnlyList<Documento>> ListarAsync(long simuladoId, CancellationToken ct)
        => await db.Set<Documento>().Where(d => d.SimuladoId == simuladoId).OrderBy(d => d.Id).ToListAsync(ct);

    public Task<Documento?> ObterAsync(Guid publicId, CancellationToken ct)
        => db.Set<Documento>().FirstOrDefaultAsync(d => d.PublicId == publicId, ct);

    public void Adicionar(Documento documento) => db.Set<Documento>().Add(documento);

    public void Remover(Documento documento) => db.Set<Documento>().Remove(documento);
}
