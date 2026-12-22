using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Jobs.Contracts;

public sealed class FiltroJobsRequest : ParametrosListagem
{
    public TipoJob? Tipo { get; set; }

    public EstadoJob? Estado { get; set; }

    public Guid? ReferenciaId { get; set; }
}

public sealed record ReferenciaJobResponse(string Tipo, Guid Id);

public sealed record JobResponse(
    Guid Id,
    TipoJob Tipo,
    EstadoJob Estado,
    ReferenciaJobResponse Referencia,
    int Total,
    int Processados,
    int Falhas,
    string? Erro,
    int Tentativas,
    DateTime CriadoEm,
    DateTime AtualizadoEm,
    DateTime? ConcluidoEm);

public sealed record JobReprocessadoResponse(Guid JobId, EstadoJob Estado);

public interface IJobService
{
    Task<ResultadoPaginado<JobResponse>> ListarAsync(FiltroJobsRequest filtro, CancellationToken ct);

    Task<JobResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<JobReprocessadoResponse> ReprocessarAsync(Guid id, CancellationToken ct);
}
