using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Dados.Consultas;

namespace SistemaCorrecao.Cadastros.Infra.Dados;

/// <summary>Leitura dos cadastros pelos outros módulos; o filtro global de cliente vale aqui.</summary>
internal sealed class ConsultaCadastros(AppDbContext db) : IConsultaCadastros
{
    public async Task<IReadOnlyList<TurmaRef>> TurmasAsync(IReadOnlyCollection<Guid> publicIds, CancellationToken ct)
        => await Referencias(db.Set<Turma>().Where(t => publicIds.Contains(t.PublicId))).ToListAsync(ct);

    public async Task<IReadOnlyList<TurmaRef>> TurmasPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => await Referencias(db.Set<Turma>().Where(t => ids.Contains(t.Id))).ToListAsync(ct);

    public Task<TurmaRef?> TurmaPorCodigoAsync(int codigo, CancellationToken ct)
        => Referencias(db.Set<Turma>().Where(t => t.Codigo == codigo)).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<AlunoRef>> AlunosDasTurmasAsync(
        IReadOnlyCollection<long> turmaIds, CancellationToken ct)
        => await Referencias(db.Set<Aluno>().Where(a => a.Ativo && turmaIds.Contains(a.TurmaId))
                .OrderBy(a => a.Nome).ThenBy(a => a.Id))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<AlunoRef>> AlunosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => await Referencias(db.Set<Aluno>().Where(a => ids.Contains(a.Id))).ToListAsync(ct);

    public Task<AlunoRef?> AlunoAsync(Guid publicId, CancellationToken ct)
        => Referencias(db.Set<Aluno>().Where(a => a.PublicId == publicId)).FirstOrDefaultAsync(ct);

    public Task<AlunoRef?> AlunoPorMatriculaAsync(string matricula, CancellationToken ct)
        => Referencias(db.Set<Aluno>().Where(a => a.Matricula == matricula)).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<AlunoRef>> BuscarAlunosAsync(string termo, CancellationToken ct)
        => string.IsNullOrWhiteSpace(termo)
            ? []
            : await Referencias(db.Set<Aluno>().Buscar(termo.Trim(), a => a.Nome, a => a.Matricula)
                    .OrderBy(a => a.Nome).ThenBy(a => a.Id))
                .ToListAsync(ct);

    private IQueryable<TurmaRef> Referencias(IQueryable<Turma> turmas)
        => from t in turmas.AsNoTracking()
           join u in db.Unidades on t.UnidadeId equals u.Id
           select new TurmaRef(
               t.Id, t.PublicId, t.Codigo, t.Serie, t.Nome, t.Turno, t.AnoLetivo, u.Id, u.PublicId, u.Codigo,
               u.Nome, t.Ativo, t.AtualizadoEm);

    private static IQueryable<AlunoRef> Referencias(IQueryable<Aluno> alunos)
        => alunos.AsNoTracking().Select(a => new AlunoRef(
            a.Id, a.PublicId, a.Matricula, a.Nome, a.TurmaId, a.Situacao, a.Ativo, a.AtualizadoEm));
}
