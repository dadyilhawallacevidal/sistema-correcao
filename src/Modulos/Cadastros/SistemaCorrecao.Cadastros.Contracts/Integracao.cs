using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Cadastros.Contracts;

public sealed record TurmaRef(
    long Id,
    Guid PublicId,
    int Codigo,
    string Serie,
    string Nome,
    Turno Turno,
    int AnoLetivo,
    long UnidadeId,
    Guid UnidadePublicId,
    int UnidadeCodigo,
    string UnidadeNome,
    bool Ativo,
    DateTime AtualizadoEm);

public sealed record AlunoRef(
    long Id,
    Guid PublicId,
    string Matricula,
    string Nome,
    long TurmaId,
    SituacaoAluno Situacao,
    bool Ativo,
    DateTime AtualizadoEm);

/// <summary>
/// O que os outros módulos leem dos cadastros. Vale o cliente ativo (filtro global); o escopo de unidade
/// <b>não</b> é aplicado aqui: quem chama filtra por <see cref="TurmaRef.UnidadeId"/>. O que não existe
/// (ou é de outro cliente) simplesmente não vem.
/// </summary>
public interface IConsultaCadastros
{
    Task<IReadOnlyList<TurmaRef>> TurmasAsync(IReadOnlyCollection<Guid> publicIds, CancellationToken ct);

    Task<IReadOnlyList<TurmaRef>> TurmasPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    Task<TurmaRef?> TurmaPorCodigoAsync(int codigo, CancellationToken ct);

    /// <summary>Alunos ativos das turmas, em qualquer situação (quem gera cartão filtra a situação).</summary>
    Task<IReadOnlyList<AlunoRef>> AlunosDasTurmasAsync(IReadOnlyCollection<long> turmaIds, CancellationToken ct);

    /// <summary>Inclui inativos (resultados e cartões antigos continuam mostrando o nome).</summary>
    Task<IReadOnlyList<AlunoRef>> AlunosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    Task<AlunoRef?> AlunoAsync(Guid publicId, CancellationToken ct);

    Task<AlunoRef?> AlunoPorMatriculaAsync(string matricula, CancellationToken ct);

    /// <summary>Busca por nome ou matrícula, sem diferenciar acento e caixa.</summary>
    Task<IReadOnlyList<AlunoRef>> BuscarAlunosAsync(string termo, CancellationToken ct);
}
