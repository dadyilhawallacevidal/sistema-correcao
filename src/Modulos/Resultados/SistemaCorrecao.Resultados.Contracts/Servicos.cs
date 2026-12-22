using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Resultados.Contracts;

/// <summary>Consultas e exportações de um simulado, no cliente ativo e no escopo de unidade de quem chama.</summary>
public interface IResultadoService
{
    Task<ResultadoPaginado<ResultadoAlunoResponse>> ListarAsync(
        Guid simuladoId, FiltroResultadosRequest filtro, CancellationToken ct);

    Task<ResultadoDetalheResponse> ObterAsync(Guid simuladoId, Guid alunoId, CancellationToken ct);

    Task<ResumoSimuladoResponse> ResumirAsync(Guid simuladoId, FiltroEscopoRequest filtro, CancellationToken ct);

    Task<ResultadoPaginado<ResumoTurmaResponse>> ResumirTurmasAsync(
        Guid simuladoId, FiltroResumoTurmasRequest filtro, CancellationToken ct);

    Task<ResultadoPaginado<ResumoUnidadeResponse>> ResumirUnidadesAsync(
        Guid simuladoId, FiltroResumoUnidadesRequest filtro, CancellationToken ct);

    /// <summary>Enfileira o recálculo do simulado inteiro (74) e devolve o job.</summary>
    Task<Guid> RecalcularAsync(Guid simuladoId, CancellationToken ct);
}

public interface IExportacaoDeResultados
{
    Task<ArquivoExportado> CsvAsync(Guid simuladoId, FiltroEscopoRequest filtro, CancellationToken ct);

    Task<ArquivoExportado> XlsxAsync(Guid simuladoId, FiltroEscopoRequest filtro, CancellationToken ct);
}
