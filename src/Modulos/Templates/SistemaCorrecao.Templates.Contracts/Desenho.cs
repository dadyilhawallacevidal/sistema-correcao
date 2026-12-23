using System.Text.Json;

namespace SistemaCorrecao.Templates.Contracts;

/// <summary><c>PUT /templates/{id}/desenho</c>. <paramref name="Revisao"/> é a que o editor leu (0 na primeira vez).</summary>
/// <param name="Documento">Documento <c>desenho-v1</c>; o módulo o interpreta com as próprias opções.</param>
public sealed record SalvarDesenhoRequest(int? Revisao, JsonElement? Documento);

public sealed record RenderizarDesenhoRequest(int? Revisao, string? Motivo);

public sealed record ImportarDesenhoRequest(int? Revisao);

/// <summary>Template de onde veio a cópia ou a conversão.</summary>
public sealed record OrigemDoDesenhoResponse(Guid Id, int CodigoQr, string Nome);

/// <summary>Flags e código de deficiência que o desenho deste template tem de ter.</summary>
public sealed record PerfilDoDesenhoResponse(IReadOnlyList<string> Flags, string LetrasCodigo, int PorLinha);

/// <summary>Há logo em PNG ou JPEG.</summary>
public sealed record LogosDoDesenhoResponse(bool Cliente, bool Empresa);

public sealed record ProblemaDoDesenhoResponse(string Codigo, string Mensagem, string? ElementoId);

/// <param name="Revisao">0 = ainda não há desenho (documento vazio).</param>
public sealed record DesenhoResponse(
    int Revisao,
    JsonElement Documento,
    bool Importado,
    OrigemDoDesenhoResponse? ImportadoDe,
    DateTime? AtualizadoEm,
    PerfilDoDesenhoResponse Perfil,
    LogosDoDesenhoResponse Logos,
    IReadOnlyList<ProblemaDoDesenhoResponse> Problemas);
