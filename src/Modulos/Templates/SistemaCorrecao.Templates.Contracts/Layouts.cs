namespace SistemaCorrecao.Templates.Contracts;

public sealed record RegiaoRequest(int? X, int? Y, int? Largura, int? Altura);

public sealed record ParametrosExtracaoRequest(RegiaoRequest? Qr, int? MinimoAlternativas, int? MinimoLinhasPorColuna);

public sealed record ExtrairLayoutRequest(string? Motivo, ParametrosExtracaoRequest? Parametros);

/// <summary>202 da extração: o job e a versão criada.</summary>
public sealed record ExtracaoAceitaResponse(Guid JobId, Guid LayoutId, int Versao);

public sealed record RegiaoResponse(int X, int Y, int Largura, int Altura);

public sealed record LayoutResumoResponse(
    Guid Id, int Versao, string Situacao, string Origem, bool Consistente, string Motivo, DateTime CriadoEm);

public sealed record LayoutResponse(
    Guid Id,
    int Versao,
    string Situacao,
    string Origem,
    string Motivo,
    int Largura,
    int Altura,
    int QtdQuestoes,
    int QtdAlternativas,
    int QtdFlags,
    int QtdCodigoDeficiencia,
    int CirculosIgnorados,
    bool Consistente,
    IReadOnlyList<string> Divergencias,
    RegiaoResponse Qr,
    DateTime? PublicadoEm);

public sealed record PublicacaoResponse(Guid Id, int Versao, string Situacao, DateTime PublicadoEm);

public sealed record ArquivamentoLayoutResponse(Guid Id, int Versao, string Situacao);
