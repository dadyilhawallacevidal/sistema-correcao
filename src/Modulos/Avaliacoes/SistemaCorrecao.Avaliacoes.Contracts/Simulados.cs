using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Avaliacoes.Contracts;

public sealed class FiltroSimuladosRequest : ParametrosListagem
{
    public int? AnoLetivo { get; set; }

    public SituacaoSimulado? Situacao { get; set; }

    /// <summary>Padrão <c>true</c>.</summary>
    public bool? Ativo { get; set; }
}

public sealed record SalvarSimuladoRequest(
    string? Nome,
    int? AnoLetivo,
    DateOnly? PeriodoInicio,
    DateOnly? PeriodoFim,
    IReadOnlyList<Guid>? TurmaIds);

public sealed record TransicaoRequest(SituacaoSimulado? Para, bool? ConfirmarPendencias);

public sealed record SimuladoItemResponse(
    Guid Id,
    int Codigo,
    string Nome,
    int AnoLetivo,
    DateOnly PeriodoInicio,
    DateOnly PeriodoFim,
    SituacaoSimulado Situacao,
    bool Ativo,
    int QuantidadeTurmas,
    int? QtdQuestoes,
    int CartoesLidos,
    int Participantes);

public sealed record SimuladoCriadoResponse(Guid Id, int Codigo, SituacaoSimulado Situacao, bool TemProva);

public sealed record TurmaDoSimuladoResponse(Guid Id, string Nome, string UnidadeNome, int Alunos);

public sealed record PendenciasResponse(int Revisao, int Alertas, int Erros);

public sealed record SimuladoResponse(
    Guid Id,
    int Codigo,
    string Nome,
    int AnoLetivo,
    DateOnly PeriodoInicio,
    DateOnly PeriodoFim,
    SituacaoSimulado Situacao,
    bool Ativo,
    IReadOnlyList<TurmaDoSimuladoResponse> Turmas,
    bool TemProva,
    bool GabaritoCompleto,
    PendenciasResponse Pendencias,
    int CartoesLidos,
    int PendenciasRevisao,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public sealed record SituacaoResponse(Guid Id, SituacaoSimulado Situacao);

public interface ISimuladoService
{
    Task<ResultadoPaginado<SimuladoItemResponse>> ListarAsync(FiltroSimuladosRequest filtro, CancellationToken ct);

    Task<SimuladoResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<SimuladoCriadoResponse> CriarAsync(SalvarSimuladoRequest request, CancellationToken ct);

    Task<SimuladoResponse> AtualizarAsync(Guid id, SalvarSimuladoRequest request, CancellationToken ct);

    Task ExcluirAsync(Guid id, CancellationToken ct);

    Task<SituacaoResponse> TransicionarAsync(Guid id, TransicaoRequest request, CancellationToken ct);
}
