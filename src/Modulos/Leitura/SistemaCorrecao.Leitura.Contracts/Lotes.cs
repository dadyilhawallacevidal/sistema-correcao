using System.Text.Json.Serialization;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Contracts;

public sealed record ArquivoDoLote(
    string Nome,
    bool Aceito,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] int? Paginas = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Motivo = null);

public sealed record LoteEnviado(Guid Id, string Codigo, Guid JobId, IReadOnlyList<ArquivoDoLote> Arquivos);

public sealed record ContadoresDoLote(
    int Recebido,
    int Processando,
    int Lido,
    int RequerRevisao,
    int Revisado,
    int NaoIdentificado,
    int Duplicado,
    int Erro,
    int Descartado);

public sealed record LoteItem(
    Guid Id,
    string Codigo,
    EstadoLote Estado,
    string? SimuladoNome,
    string EnviadoPor,
    DateTime CriadoEm,
    int TotalPaginas,
    ContadoresDoLote Contadores);

public sealed record LoteDetalhe(
    Guid Id,
    string Codigo,
    EstadoLote Estado,
    int TotalPaginas,
    Guid? JobId,
    ContadoresDoLote Contadores,
    IReadOnlyList<ArquivoDoLote> Arquivos,
    string? SimuladoNome,
    string EnviadoPor,
    DateTime CriadoEm);

public sealed record ReprocessarLoteRequest(IReadOnlyList<EstadoCartao>? Apenas, string? Motivo);

public sealed record LoteReprocessado(Guid JobId, int Cartoes);

/// <summary><c>De</c> e <c>Ate</c> são datas (UTC), inclusive.</summary>
public sealed class FiltroDeLotesRequest : ParametrosListagem
{
    public Guid? SimuladoId { get; set; }

    public EstadoLote? Estado { get; set; }

    public DateOnly? De { get; set; }

    public DateOnly? Ate { get; set; }
}
