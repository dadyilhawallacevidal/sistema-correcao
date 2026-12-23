using System.Text.Json;
using SistemaCorrecao.Compartilhado.Arquivos;

namespace SistemaCorrecao.Templates.Contracts;

/// <summary><c>PUT /templates/{id}/desenho</c>. <paramref name="Revisao"/> é a que o editor leu (0 na primeira vez).</summary>
/// <param name="Documento">Documento <c>desenho-v1</c>; o módulo o interpreta com as próprias opções.</param>
public sealed record SalvarDesenhoRequest(int? Revisao, JsonElement? Documento);

public sealed record RenderizarDesenhoRequest(int? Revisao, string? Motivo);

/// <param name="RecuperarConteudo">Omitido = verdadeiro.</param>
public sealed record ImportarDesenhoRequest(int? Revisao, bool? RecuperarConteudo = null);

/// <summary><c>POST /templates/{id}/desenho/importar-de-arquivo</c>.</summary>
/// <param name="Revisao">0 = não há desenho.</param>
/// <param name="VersaoLayout">Omitida: a publicada, senão a mais recente do master atual, senão a mais recente com layout.</param>
/// <param name="RecuperarConteudo">Omitido = verdadeiro.</param>
public sealed record ImportarDeArquivoRequest(int? Revisao, int? VersaoLayout = null, bool? RecuperarConteudo = null);

/// <summary>Quantos componentes a recuperação produziu e quantas regiões ela descartou.</summary>
public sealed record RecuperadosResponse(int Textos, int Imagens, int Linhas, int Retangulos, int Ignorados);

public sealed record AvisoDeImportacaoResponse(string Codigo, string Mensagem);

/// <summary>Uma imagem do repositório do template.</summary>
/// <param name="Referenciada">Usada pelo desenho salvo (não pode ser apagada).</param>
public sealed record ImagemDoDesenhoResponse(Guid ImagemId, int Largura, int Altura, long Bytes, bool Referenciada);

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
    IReadOnlyList<ProblemaDoDesenhoResponse> Problemas)
{
    /// <summary>Só nas duas rotas de importação; nulo quando nada foi segmentado.</summary>
    public RecuperadosResponse? Recuperados { get; init; }

    /// <summary>Só nas duas rotas de importação.</summary>
    public IReadOnlyList<AvisoDeImportacaoResponse> Avisos { get; init; } = [];
}

/// <summary>O repositório de imagens de um template (contrato <c>api-desenho-v2</c>).</summary>
public interface IImagensDoDesenhoService
{
    Task<IReadOnlyList<ImagemDoDesenhoResponse>> ListarAsync(Guid templateId, CancellationToken ct);

    /// <param name="conteudo">PNG ou JPEG de até <see cref="LimitesDeImagem.BytesMaximos"/>.</param>
    Task<ImagemDoDesenhoResponse> EnviarAsync(Guid templateId, Stream conteudo, CancellationToken ct);

    Task<ArquivoAberto> AbrirAsync(Guid templateId, Guid imagemId, CancellationToken ct);

    /// <summary>Só a não referenciada pelo desenho salvo.</summary>
    Task ApagarAsync(Guid templateId, Guid imagemId, CancellationToken ct);
}

public static class LimitesDeImagem
{
    public const int BytesMaximos = 5 * 1024 * 1024;
}
