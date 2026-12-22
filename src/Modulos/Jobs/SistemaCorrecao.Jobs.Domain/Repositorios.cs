using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Jobs.Domain;

/// <summary>Sem <paramref name="ReferenciaId"/>, os <c>LerCartao</c> (um por página) ficam de fora.</summary>
public sealed record FiltroJobs(TipoJob? Tipo, EstadoJob? Estado, Guid? ReferenciaId, long? CriadoPor);

public interface IJobRepositorio
{
    Task<Job?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Pagina<Job>> ListarAsync(Consulta consulta, FiltroJobs filtro, CancellationToken ct);
}
