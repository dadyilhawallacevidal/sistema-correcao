namespace SistemaCorrecao.Templates.Contracts;

public sealed record RegiaoRequest(int? X, int? Y, int? Largura, int? Altura);

public sealed record ParametrosExtracaoRequest(RegiaoRequest? Qr, int? MinimoAlternativas, int? MinimoLinhasPorColuna);

public sealed record ExtrairLayoutRequest(string? Motivo, ParametrosExtracaoRequest? Parametros);

/// <summary>202 da extração: o job e a versão criada.</summary>
public sealed record ExtracaoAceitaResponse(Guid JobId, Guid LayoutId, int Versao);

public sealed record RegiaoResponse(int X, int Y, int Largura, int Altura);

/// <param name="Bloqueios">Códigos dos avisos que impedem publicar esta versão; vazio nas demais.</param>
public sealed record LayoutResumoResponse(
    Guid Id,
    int Versao,
    string Situacao,
    string Origem,
    bool Consistente,
    string Motivo,
    DateTime CriadoEm,
    IReadOnlyList<string> Bloqueios);

/// <summary>Aviso de conferência de uma versão desenhada; as coordenadas são pontos do master.</summary>
public sealed record AvisoDoLayoutResponse(
    string Codigo, string Mensagem, string? ElementoId, int? X, int? Y, bool Bloqueante);

/// <param name="Posicoes">As da versão desenhada; nulo nas demais.</param>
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
    DateTime? PublicadoEm,
    IReadOnlyList<AvisoDoLayoutResponse> Avisos,
    bool Importado,
    IReadOnlyList<PosicaoResponse>? Posicoes);

public sealed record PublicacaoResponse(Guid Id, int Versao, string Situacao, DateTime PublicadoEm);

public sealed record ArquivamentoLayoutResponse(Guid Id, int Versao, string Situacao);
