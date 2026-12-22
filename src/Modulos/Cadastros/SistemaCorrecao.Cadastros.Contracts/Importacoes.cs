using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Cadastros.Contracts;

/// <param name="Mapeamento">Campo (<see cref="CampoImportacao"/>) → nome da coluna.</param>
public sealed record SalvarMapeamentoRequest(IReadOnlyDictionary<string, string?>? Mapeamento, bool? AtualizarExistentes);

public sealed record ConfirmarImportacaoRequest(bool? IgnorarAvisos);

public sealed class FiltroLinhasRequest : ParametrosListagem
{
    public ResultadoLinha? Resultado { get; set; }
}

public sealed record ColunaResponse(string Nome, IReadOnlyList<string> Amostras);

public sealed record ImportacaoEnviadaResponse(
    Guid Id,
    EstadoImportacao Estado,
    string NomeArquivo,
    int TotalLinhas,
    IReadOnlyList<ColunaResponse> Colunas,
    IReadOnlyDictionary<string, string> MapeamentoSugerido);

public sealed record ImportacaoResponse(
    Guid Id,
    EstadoImportacao Estado,
    string NomeArquivo,
    int AnoLetivo,
    bool AtualizarExistentes,
    int TotalLinhas,
    int Prontas,
    int Avisos,
    int Erros,
    int Importadas,
    Guid? JobId,
    IReadOnlyList<ColunaResponse> Colunas,
    IReadOnlyDictionary<string, string> Mapeamento,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public sealed record MensagemResponse(string? Campo, string Texto);

public sealed record LinhaImportacaoResponse(
    int Linha,
    string? Matricula,
    string? Nome,
    DateOnly? DataNascimento,
    string? UnidadeTexto,
    string? TurmaTexto,
    string? SerieTexto,
    string? TurnoTexto,
    string? SituacaoTexto,
    ResultadoLinha Resultado,
    AcaoLinhaImportacao Acao,
    IReadOnlyList<MensagemResponse> Mensagens);

public interface IImportacaoService
{
    /// <param name="nomeArquivo">Só para exibição.</param>
    /// <param name="conteudo">Planilha XLSX, num stream com posicionamento.</param>
    /// <param name="anoLetivo">Texto do formulário.</param>
    Task<ImportacaoEnviadaResponse> EnviarAsync(string nomeArquivo, Stream conteudo, string? anoLetivo, CancellationToken ct);

    Task<ImportacaoResponse> ObterAsync(Guid id, CancellationToken ct);

    /// <returns>Id do job de conferência.</returns>
    Task<Guid> MapearAsync(Guid id, SalvarMapeamentoRequest request, CancellationToken ct);

    Task<ResultadoPaginado<LinhaImportacaoResponse>> ListarLinhasAsync(
        Guid id, FiltroLinhasRequest filtro, CancellationToken ct);

    Task<byte[]> RelatorioAsync(Guid id, CancellationToken ct);

    /// <returns>Id do job de gravação.</returns>
    Task<Guid> ConfirmarAsync(Guid id, ConfirmarImportacaoRequest request, CancellationToken ct);

    Task CancelarAsync(Guid id, CancellationToken ct);
}
