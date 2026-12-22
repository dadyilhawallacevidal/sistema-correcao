using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Cadastros.Domain;

/// <summary>Turma com o que a tela mostra junto dela.</summary>
public sealed record TurmaDetalhe(Turma Turma, Guid UnidadePublicId, string UnidadeNome, int QuantidadeAlunos);

public sealed record AlunoDetalhe(Aluno Aluno, Turma Turma, string UnidadeNome);

public sealed record AlunoComUnidade(Aluno Aluno, long UnidadeId);

public sealed record FiltroDeTurmas(
    long? UnidadeDoEscopo,
    Guid? UnidadeId,
    int? AnoLetivo,
    string? Serie,
    Turno? Turno,
    bool? Ativo);

public sealed record FiltroDeAlunos(
    long? UnidadeDoEscopo,
    Guid? UnidadeId,
    Guid? TurmaId,
    int? AnoLetivo,
    SituacaoAluno? Situacao,
    bool? Ativo);

public interface ITurmaRepositorio
{
    /// <summary>Rastreada, para alteração.</summary>
    Task<Turma?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<TurmaDetalhe?> ObterDetalheAsync(Guid publicId, CancellationToken ct);

    Task<Pagina<TurmaDetalhe>> ListarAsync(Consulta consulta, FiltroDeTurmas filtro, CancellationToken ct);

    Task<bool> ExisteAsync(
        long unidadeId, int anoLetivo, string serie, string nome, Turno turno, long? ignorarId, CancellationToken ct);

    Task<bool> TemAlunoAtivoAsync(long turmaId, CancellationToken ct);

    Task<IReadOnlyList<TurmaParaImportacao>> ListarAtivasDoAnoAsync(int anoLetivo, long? unidadeId, CancellationToken ct);

    void Adicionar(Turma turma);
}

public interface IAlunoRepositorio
{
    Task<Aluno?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<AlunoDetalhe?> ObterDetalheAsync(Guid publicId, CancellationToken ct);

    Task<Pagina<AlunoDetalhe>> ListarAsync(Consulta consulta, FiltroDeAlunos filtro, CancellationToken ct);

    Task<bool> ExisteMatriculaAsync(string matricula, long? ignorarId, CancellationToken ct);

    /// <summary>Rastreados, com a unidade da turma atual.</summary>
    Task<IReadOnlyList<AlunoComUnidade>> ObterPorMatriculasAsync(
        IReadOnlyCollection<string> matriculas, CancellationToken ct);

    void Adicionar(Aluno aluno);
}

public interface IImportacaoRepositorio
{
    Task<ImportacaoAlunos?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<IReadOnlyList<ImportacaoColuna>> ColunasAsync(long importacaoId, CancellationToken ct);

    Task<IReadOnlyList<ImportacaoMapeamento>> MapeamentoAsync(long importacaoId, CancellationToken ct);

    /// <summary>Todas, com as mensagens, na ordem da planilha.</summary>
    Task<IReadOnlyList<ImportacaoLinha>> LinhasAsync(long importacaoId, CancellationToken ct);

    Task<Pagina<ImportacaoLinha>> ListarLinhasAsync(
        long importacaoId, Consulta consulta, ResultadoLinha? resultado, CancellationToken ct);

    Task ApagarMapeamentoAsync(long importacaoId, CancellationToken ct);

    Task ApagarLinhasAsync(long importacaoId, CancellationToken ct);

    /// <summary>Linhas, colunas e mapeamento.</summary>
    Task ApagarConteudoAsync(long importacaoId, CancellationToken ct);

    /// <summary>Grava o id do job sem disputar a versão com o próprio job, que já pode estar rodando.</summary>
    Task DefinirJobAsync(long importacaoId, Guid jobId, CancellationToken ct);

    /// <summary>
    /// Ainda com conteúdo: finalizadas antes da primeira data, canceladas, e <c>Enviada</c>/<c>Validada</c> criadas
    /// antes da segunda (abandonadas).
    /// </summary>
    Task<IReadOnlyList<ImportacaoAlunos>> ListarParaExpurgoAsync(
        DateTime finalizadasAte, DateTime abandonadasAte, CancellationToken ct);

    void Adicionar(ImportacaoAlunos importacao);

    void Adicionar(IEnumerable<ImportacaoColuna> colunas);

    void Adicionar(IEnumerable<ImportacaoMapeamento> mapeamento);

    void Adicionar(IEnumerable<ImportacaoLinha> linhas);
}
