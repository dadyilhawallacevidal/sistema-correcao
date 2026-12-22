using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Cadastros.Contracts;

public sealed record SalvarAlunoRequest(
    string? Matricula,
    string? Nome,
    DateOnly? DataNascimento,
    Guid? TurmaId,
    SituacaoAluno? Situacao,
    bool? Ativo);

public sealed class FiltroAlunosRequest : ParametrosListagem
{
    public Guid? UnidadeId { get; set; }

    public Guid? TurmaId { get; set; }

    public int? AnoLetivo { get; set; }

    public SituacaoAluno? Situacao { get; set; }

    public bool? Ativo { get; set; }
}

public sealed record AlunoResponse(
    Guid Id,
    string Matricula,
    string Nome,
    DateOnly? DataNascimento,
    Guid TurmaId,
    string TurmaNome,
    string UnidadeNome,
    SituacaoAluno Situacao,
    bool Ativo,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public interface IAlunoService
{
    Task<ResultadoPaginado<AlunoResponse>> ListarAsync(FiltroAlunosRequest filtro, CancellationToken ct);

    Task<AlunoResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<AlunoResponse> CriarAsync(SalvarAlunoRequest request, CancellationToken ct);

    Task<AlunoResponse> AtualizarAsync(Guid id, SalvarAlunoRequest request, CancellationToken ct);

    Task DesativarAsync(Guid id, CancellationToken ct);
}
