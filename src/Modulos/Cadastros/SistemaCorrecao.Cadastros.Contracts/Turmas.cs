using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Cadastros.Contracts;

public sealed record SalvarTurmaRequest(
    Guid? UnidadeId,
    int? AnoLetivo,
    string? Serie,
    string? Nome,
    Turno? Turno,
    bool? Ativo);

public sealed class FiltroTurmasRequest : ParametrosListagem
{
    public Guid? UnidadeId { get; set; }

    public int? AnoLetivo { get; set; }

    public string? Serie { get; set; }

    public Turno? Turno { get; set; }

    public bool? Ativo { get; set; }
}

/// <param name="QuantidadeAlunos">Só os alunos ativos.</param>
public sealed record TurmaResponse(
    Guid Id,
    int Codigo,
    Guid UnidadeId,
    string UnidadeNome,
    int AnoLetivo,
    string Serie,
    string Nome,
    Turno Turno,
    bool Ativo,
    int QuantidadeAlunos,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public interface ITurmaService
{
    Task<ResultadoPaginado<TurmaResponse>> ListarAsync(FiltroTurmasRequest filtro, CancellationToken ct);

    Task<TurmaResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<TurmaResponse> CriarAsync(SalvarTurmaRequest request, CancellationToken ct);

    Task<TurmaResponse> AtualizarAsync(Guid id, SalvarTurmaRequest request, CancellationToken ct);

    Task DesativarAsync(Guid id, CancellationToken ct);
}
