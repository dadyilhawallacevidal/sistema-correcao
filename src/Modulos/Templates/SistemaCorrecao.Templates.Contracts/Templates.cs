using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Templates.Contracts;

/// <summary>Filtros de <c>GET /templates</c> (contrato, item 18).</summary>
public sealed class FiltroTemplatesRequest : ParametrosListagem
{
    public TipoTemplate? Tipo { get; set; }

    public SituacaoTemplate? Situacao { get; set; }

    public int? QtdAlternativas { get; set; }

    public int? QtdQuestoes { get; set; }
}

public sealed record SalvarTemplateRequest(
    TipoTemplate? Tipo,
    int? CodigoQr,
    string? Nome,
    int? QtdQuestoes,
    int? QtdAlternativas,
    string? VersaoTxt,
    string? OrigemMaster = null,
    int? QtdFlags = null,
    int? QtdCodigoDeficiencia = null);

public sealed record TemplateResumoResponse(
    Guid Id,
    TipoTemplate Tipo,
    int CodigoQr,
    string Nome,
    int QtdQuestoes,
    int QtdAlternativas,
    string? VersaoTxt,
    SituacaoTemplate Situacao,
    bool TemMaster,
    int? VersaoLayoutPublicada,
    DateTime CriadoEm,
    DateTime AtualizadoEm,
    string OrigemMaster,
    bool TemDesenho,
    int? QtdFlags,
    int? QtdCodigoDeficiencia);

public sealed record LayoutPublicadoResponse(Guid Id, int Versao);

public sealed record TemplateResponse(
    Guid Id,
    TipoTemplate Tipo,
    int CodigoQr,
    string Nome,
    int QtdQuestoes,
    int QtdAlternativas,
    string? VersaoTxt,
    SituacaoTemplate Situacao,
    bool TemMaster,
    bool EmUso,
    LayoutPublicadoResponse? LayoutPublicado,
    int CalibracaoVersao,
    IReadOnlyList<PosicaoResponse> Posicoes,
    DateTime CriadoEm,
    DateTime AtualizadoEm,
    string OrigemMaster,
    bool TemDesenho,
    int? QtdFlags,
    int? QtdCodigoDeficiencia);

public sealed record SituacaoTemplateResponse(Guid Id, SituacaoTemplate Situacao);

public sealed record MasterResponse(bool TemMaster, int Largura, int Altura);

public sealed record CargaInicialRequest(string? Conjunto);

public sealed record CargaInicialResponse(int Criados, int Ignorados, IReadOnlyList<int> SemMaster);
