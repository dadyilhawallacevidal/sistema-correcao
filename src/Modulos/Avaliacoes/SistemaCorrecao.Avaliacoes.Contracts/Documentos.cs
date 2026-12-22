using SistemaCorrecao.Compartilhado.Arquivos;

namespace SistemaCorrecao.Avaliacoes.Contracts;

/// <param name="Tipo"><c>Cartoes</c> ou <c>ListaPresenca</c>.</param>
/// <param name="TurmaIds">Vazio = todas.</param>
public sealed record GerarDocumentosRequest(string? Tipo, IReadOnlyList<Guid>? TurmaIds);

public sealed record DocumentoResponse(
    Guid Id,
    string Tipo,
    Guid TurmaId,
    string TurmaNome,
    string UnidadeNome,
    int Paginas,
    long TamanhoBytes,
    DateTime GeradoEm,
    bool Desatualizado);

public sealed record DownloadDeDocumento(ArquivoAberto Arquivo, string Nome);

/// <summary>Entrada do ZIP: o arquivo é aberto só na hora de gravar.</summary>
public sealed record ItemDoZip(string Caminho, string Chave);

public sealed record ZipDeDocumentos(string Nome, IReadOnlyList<ItemDoZip> Itens);

public interface IDocumentoService
{
    /// <returns>Id do job de geração.</returns>
    Task<Guid> SolicitarAsync(Guid simuladoId, GerarDocumentosRequest request, CancellationToken ct);

    Task<IReadOnlyList<DocumentoResponse>> ListarAsync(Guid simuladoId, CancellationToken ct);

    Task<DownloadDeDocumento> BaixarAsync(Guid documentoId, CancellationToken ct);

    Task<ZipDeDocumentos> MontarZipAsync(Guid simuladoId, string? tipo, CancellationToken ct);
}
