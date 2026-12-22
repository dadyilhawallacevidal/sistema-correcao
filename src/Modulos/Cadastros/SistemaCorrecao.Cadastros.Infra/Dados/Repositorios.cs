using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Dados.Consultas;

namespace SistemaCorrecao.Cadastros.Infra.Dados;

public sealed class TurmaRepositorio(AppDbContext db) : ITurmaRepositorio
{
    private IQueryable<Turma> Turmas => db.Set<Turma>();

    public Task<Turma?> ObterAsync(Guid publicId, CancellationToken ct)
        => Turmas.FirstOrDefaultAsync(t => t.PublicId == publicId, ct);

    public async Task<TurmaDetalhe?> ObterDetalheAsync(Guid publicId, CancellationToken ct)
        => (await DetalharAsync(Turmas.AsNoTracking().Where(t => t.PublicId == publicId), ct)).SingleOrDefault();

    public async Task<Pagina<TurmaDetalhe>> ListarAsync(Consulta consulta, FiltroDeTurmas filtro, CancellationToken ct)
    {
        var query = Turmas.AsNoTracking();
        if (filtro.UnidadeDoEscopo is { } escopo)
        {
            query = query.Where(t => t.UnidadeId == escopo);
        }

        if (filtro.UnidadeId is { } unidade)
        {
            query = query.Where(t => db.Unidades.Any(u => u.Id == t.UnidadeId && u.PublicId == unidade));
        }

        if (filtro.AnoLetivo is { } ano)
        {
            query = query.Where(t => t.AnoLetivo == ano);
        }

        if (filtro.Serie is { } serie)
        {
            query = query.Where(t => t.Serie == serie);
        }

        if (filtro.Turno is { } turno)
        {
            query = query.Where(t => t.Turno == turno);
        }

        if (filtro.Ativo is { } ativo)
        {
            query = query.Where(t => t.Ativo == ativo);
        }

        if (consulta.Busca is { } busca)
        {
            query = query.Buscar(busca, t => t.Nome, t => t.Serie);
        }

        var total = await query.CountAsync(ct);
        var itens = await DetalharAsync(Ordenar(query, consulta).Skip(consulta.Pular).Take(consulta.Pegar), ct);

        return new Pagina<TurmaDetalhe>(itens, total);
    }

    public Task<bool> ExisteAsync(
        long unidadeId, int anoLetivo, string serie, string nome, Turno turno, long? ignorarId, CancellationToken ct)
        => Turmas.AnyAsync(
            t => t.UnidadeId == unidadeId && t.AnoLetivo == anoLetivo && t.Serie == serie && t.Nome == nome
                && t.Turno == turno && t.Id != ignorarId,
            ct);

    public Task<bool> TemAlunoAtivoAsync(long turmaId, CancellationToken ct)
        => db.Set<Aluno>().AnyAsync(a => a.TurmaId == turmaId && a.Ativo, ct);

    public async Task<IReadOnlyList<TurmaParaImportacao>> ListarAtivasDoAnoAsync(
        int anoLetivo, long? unidadeId, CancellationToken ct)
        => await Turmas
            .Where(t => t.Ativo && t.AnoLetivo == anoLetivo && (unidadeId == null || t.UnidadeId == unidadeId))
            .Select(t => new TurmaParaImportacao(t.Id, t.UnidadeId, t.Serie, t.Nome, t.Turno))
            .ToListAsync(ct);

    public void Adicionar(Turma turma) => db.Set<Turma>().Add(turma);

    private async Task<List<TurmaDetalhe>> DetalharAsync(IQueryable<Turma> query, CancellationToken ct)
    {
        var alunos = db.Set<Aluno>();
        var linhas = await query
            .Select(t => new
            {
                Turma = t,
                Unidade = db.Unidades.Where(u => u.Id == t.UnidadeId).Select(u => new { u.PublicId, u.Nome }).First(),
                Alunos = alunos.Count(a => a.TurmaId == t.Id && a.Ativo),
            })
            .ToListAsync(ct);

        return [.. linhas.Select(l => new TurmaDetalhe(l.Turma, l.Unidade.PublicId, l.Unidade.Nome, l.Alunos))];
    }

    private static IQueryable<Turma> Ordenar(IQueryable<Turma> query, Consulta consulta)
    {
        IOrderedQueryable<Turma> Por<TChave>(Expression<Func<Turma, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo switch
        {
            "serie" => Por(t => t.Serie).ThenBy(t => t.Nome),
            "anoLetivo" => Por(t => t.AnoLetivo).ThenBy(t => t.Serie).ThenBy(t => t.Nome),
            _ => Por(t => t.Nome).ThenBy(t => t.Serie),
        };

        return ordenada.ThenBy(t => t.Id);
    }
}

public sealed class AlunoRepositorio(AppDbContext db) : IAlunoRepositorio
{
    private IQueryable<Aluno> Alunos => db.Set<Aluno>();

    public Task<Aluno?> ObterAsync(Guid publicId, CancellationToken ct)
        => Alunos.FirstOrDefaultAsync(a => a.PublicId == publicId, ct);

    public async Task<AlunoDetalhe?> ObterDetalheAsync(Guid publicId, CancellationToken ct)
        => (await DetalharAsync(Alunos.AsNoTracking().Where(a => a.PublicId == publicId), ct)).SingleOrDefault();

    public async Task<Pagina<AlunoDetalhe>> ListarAsync(Consulta consulta, FiltroDeAlunos filtro, CancellationToken ct)
    {
        var query = Alunos.AsNoTracking();
        var turmas = db.Set<Turma>().AsQueryable();
        if (filtro.UnidadeDoEscopo is { } escopo)
        {
            query = query.Where(a => turmas.Any(t => t.Id == a.TurmaId && t.UnidadeId == escopo));
        }

        if (filtro.UnidadeId is { } unidade)
        {
            query = query.Where(a => turmas.Any(
                t => t.Id == a.TurmaId && db.Unidades.Any(u => u.Id == t.UnidadeId && u.PublicId == unidade)));
        }

        if (filtro.TurmaId is { } turma)
        {
            query = query.Where(a => turmas.Any(t => t.Id == a.TurmaId && t.PublicId == turma));
        }

        if (filtro.AnoLetivo is { } ano)
        {
            query = query.Where(a => turmas.Any(t => t.Id == a.TurmaId && t.AnoLetivo == ano));
        }

        if (filtro.Situacao is { } situacao)
        {
            query = query.Where(a => a.Situacao == situacao);
        }

        if (filtro.Ativo is { } ativo)
        {
            query = query.Where(a => a.Ativo == ativo);
        }

        if (consulta.Busca is { } busca)
        {
            query = query.Buscar(busca, a => a.Nome, a => a.Matricula);
        }

        var total = await query.CountAsync(ct);
        var itens = await DetalharAsync(Ordenar(query, consulta).Skip(consulta.Pular).Take(consulta.Pegar), ct);

        return new Pagina<AlunoDetalhe>(itens, total);
    }

    public Task<bool> ExisteMatriculaAsync(string matricula, long? ignorarId, CancellationToken ct)
        => Alunos.AnyAsync(a => a.Matricula == matricula && a.Id != ignorarId, ct);

    public async Task<IReadOnlyList<AlunoComUnidade>> ObterPorMatriculasAsync(
        IReadOnlyCollection<string> matriculas, CancellationToken ct)
    {
        var turmas = db.Set<Turma>();
        var linhas = await Alunos
            .Where(a => matriculas.Contains(a.Matricula))
            .Select(a => new
            {
                Aluno = a,
                UnidadeId = turmas.Where(t => t.Id == a.TurmaId).Select(t => t.UnidadeId).First(),
            })
            .ToListAsync(ct);

        return [.. linhas.Select(l => new AlunoComUnidade(l.Aluno, l.UnidadeId))];
    }

    public void Adicionar(Aluno aluno) => db.Set<Aluno>().Add(aluno);

    private async Task<List<AlunoDetalhe>> DetalharAsync(IQueryable<Aluno> query, CancellationToken ct)
    {
        var turmas = db.Set<Turma>();
        var linhas = await query
            .Select(a => new
            {
                Aluno = a,
                Turma = turmas.First(t => t.Id == a.TurmaId),
                Unidade = turmas
                    .Where(t => t.Id == a.TurmaId)
                    .Select(t => db.Unidades.Where(u => u.Id == t.UnidadeId).Select(u => u.Nome).First())
                    .First(),
            })
            .ToListAsync(ct);

        return [.. linhas.Select(l => new AlunoDetalhe(l.Aluno, l.Turma, l.Unidade))];
    }

    private static IQueryable<Aluno> Ordenar(IQueryable<Aluno> query, Consulta consulta)
    {
        IOrderedQueryable<Aluno> Por<TChave>(Expression<Func<Aluno, TChave>> chave)
            => consulta.Decrescente ? query.OrderByDescending(chave) : query.OrderBy(chave);

        var ordenada = consulta.Campo switch
        {
            "matricula" => Por(a => a.Matricula),
            "criadoEm" => Por(a => a.CriadoEm),
            _ => Por(a => a.Nome),
        };

        return ordenada.ThenBy(a => a.Id);
    }
}

public sealed class ImportacaoRepositorio(AppDbContext db) : IImportacaoRepositorio
{
    public Task<ImportacaoAlunos?> ObterAsync(Guid publicId, CancellationToken ct)
        => db.Set<ImportacaoAlunos>().FirstOrDefaultAsync(i => i.PublicId == publicId, ct);

    public async Task<IReadOnlyList<ImportacaoColuna>> ColunasAsync(long importacaoId, CancellationToken ct)
        => await db.Set<ImportacaoColuna>()
            .AsNoTracking()
            .Where(c => c.ImportacaoId == importacaoId)
            .OrderBy(c => c.Posicao)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ImportacaoMapeamento>> MapeamentoAsync(long importacaoId, CancellationToken ct)
        => await db.Set<ImportacaoMapeamento>()
            .AsNoTracking()
            .Where(m => m.ImportacaoId == importacaoId)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ImportacaoLinha>> LinhasAsync(long importacaoId, CancellationToken ct)
        => await ComMensagens(importacaoId).OrderBy(l => l.Linha).ToListAsync(ct);

    public async Task<Pagina<ImportacaoLinha>> ListarLinhasAsync(
        long importacaoId, Consulta consulta, ResultadoLinha? resultado, CancellationToken ct)
    {
        var query = ComMensagens(importacaoId);
        if (resultado is { } filtro)
        {
            query = query.Where(l => l.Resultado == filtro);
        }

        var total = await query.CountAsync(ct);
        var ordenada = consulta.Decrescente ? query.OrderByDescending(l => l.Linha) : query.OrderBy(l => l.Linha);
        var itens = await ordenada.Skip(consulta.Pular).Take(consulta.Pegar).ToListAsync(ct);

        return new Pagina<ImportacaoLinha>(itens, total);
    }

    public Task ApagarMapeamentoAsync(long importacaoId, CancellationToken ct)
        => db.Set<ImportacaoMapeamento>().Where(m => m.ImportacaoId == importacaoId).ExecuteDeleteAsync(ct);

    // As mensagens saem em cascata, no banco.
    public Task ApagarLinhasAsync(long importacaoId, CancellationToken ct)
        => db.Set<ImportacaoLinha>().Where(l => l.ImportacaoId == importacaoId).ExecuteDeleteAsync(ct);

    public async Task ApagarConteudoAsync(long importacaoId, CancellationToken ct)
    {
        await ApagarLinhasAsync(importacaoId, ct);
        await ApagarMapeamentoAsync(importacaoId, ct);
        await db.Set<ImportacaoColuna>().Where(c => c.ImportacaoId == importacaoId).ExecuteDeleteAsync(ct);
    }

    public Task DefinirJobAsync(long importacaoId, Guid jobId, CancellationToken ct)
        => db.Set<ImportacaoAlunos>()
            .Where(i => i.Id == importacaoId)
            .ExecuteUpdateAsync(s => s.SetProperty(i => i.JobId, jobId), ct);

    public async Task<IReadOnlyList<ImportacaoAlunos>> ListarParaExpurgoAsync(
        DateTime finalizadasAte, DateTime abandonadasAte, CancellationToken ct)
        => await db.Set<ImportacaoAlunos>()
            .Where(i => !i.ConteudoApagado
                && ((i.FinalizadaEm != null && i.FinalizadaEm < finalizadasAte)
                    // Cancelada com conteúdo: o arquivo não pôde ser apagado na hora.
                    || i.Estado == EstadoImportacao.Cancelada
                    || ((i.Estado == EstadoImportacao.Enviada || i.Estado == EstadoImportacao.Validada)
                        && i.CriadoEm < abandonadasAte)))
            .ToListAsync(ct);

    public void Adicionar(ImportacaoAlunos importacao) => db.Set<ImportacaoAlunos>().Add(importacao);

    public void Adicionar(IEnumerable<ImportacaoColuna> colunas) => db.Set<ImportacaoColuna>().AddRange(colunas);

    public void Adicionar(IEnumerable<ImportacaoMapeamento> mapeamento)
        => db.Set<ImportacaoMapeamento>().AddRange(mapeamento);

    public void Adicionar(IEnumerable<ImportacaoLinha> linhas) => db.Set<ImportacaoLinha>().AddRange(linhas);

    private IQueryable<ImportacaoLinha> ComMensagens(long importacaoId)
        => db.Set<ImportacaoLinha>()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(l => l.Mensagens)
            .Where(l => l.ImportacaoId == importacaoId);
}
