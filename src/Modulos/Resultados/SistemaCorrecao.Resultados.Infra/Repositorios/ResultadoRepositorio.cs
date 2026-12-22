using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Infra.Repositorios;

public sealed class ResultadoRepositorio(AppDbContext db, ITenantAtual tenant) : IResultadoRepositorio
{
    public async Task<IReadOnlyList<Resultado>> ListarAsync(long simuladoId, CancellationToken ct)
        => await db.Set<Resultado>()
            .AsNoTracking()
            .Include(r => r.Disciplinas)
            .AsSplitQuery()
            .Where(r => r.SimuladoId == simuladoId)
            .ToListAsync(ct);

    public Task<Resultado?> ObterAsync(long simuladoId, long alunoId, CancellationToken ct)
        => db.Set<Resultado>()
            .AsNoTracking()
            .Include(r => r.Questoes)
            .Include(r => r.Disciplinas)
            .AsSplitQuery()
            .FirstOrDefaultAsync(r => r.SimuladoId == simuladoId && r.AlunoId == alunoId, ct);

    public async Task<IReadOnlyList<ContagemPorQuestao>> ContarPorQuestaoAsync(
        long simuladoId, IReadOnlyCollection<long> alunoIds, CancellationToken ct)
    {
        var contagens = await Questoes(simuladoId, alunoIds)
            .GroupBy(x => new { x.Questao.Numero, x.Questao.Classe })
            .Select(g => new { g.Key.Numero, g.Key.Classe, Quantidade = g.Count() })
            .ToListAsync(ct);

        return [.. contagens.Select(c => new ContagemPorQuestao(c.Numero, c.Classe, c.Quantidade))];
    }

    public async Task<IReadOnlyList<RespostaGravada>> ListarRespostasAsync(
        long simuladoId, IReadOnlyCollection<long> alunoIds, CancellationToken ct)
    {
        var respostas = await Questoes(simuladoId, alunoIds)
            .Select(x => new { x.AlunoId, x.Questao.Numero, x.Questao.Tipo, x.Questao.Resposta })
            .ToListAsync(ct);

        return [.. respostas.Select(r => new RespostaGravada(r.AlunoId, r.Numero, r.Tipo, r.Resposta))];
    }

    public Task BloquearSimuladoAsync(long simuladoId, CancellationToken ct)
    {
        var chave = $"resultado:{tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio()}:{simuladoId}";
        return db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({chave}, 0))", ct);
    }

    // As questões e disciplinas caem junto, pela FK em cascata.
    public Task RemoverAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => db.Set<Resultado>()
            .Where(r => r.SimuladoId == simuladoId && (alunoId == null || r.AlunoId == alunoId))
            .ExecuteDeleteAsync(ct);

    public void Adicionar(Resultado resultado) => db.Set<Resultado>().Add(resultado);

    private IQueryable<QuestaoDoAluno> Questoes(long simuladoId, IReadOnlyCollection<long> alunoIds)
        => from resultado in db.Set<Resultado>()
           where resultado.SimuladoId == simuladoId && alunoIds.Contains(resultado.AlunoId)
           join questao in db.Set<ResultadoQuestao>() on resultado.Id equals questao.ResultadoId
           select new QuestaoDoAluno { AlunoId = resultado.AlunoId, Questao = questao };

    private sealed class QuestaoDoAluno
    {
        public long AlunoId { get; init; }

        public ResultadoQuestao Questao { get; init; } = null!;
    }
}
