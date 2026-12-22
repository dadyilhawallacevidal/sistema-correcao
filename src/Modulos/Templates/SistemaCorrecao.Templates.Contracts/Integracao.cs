using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Contracts;

public sealed record TemplateRef(
    long Id,
    Guid PublicId,
    TipoTemplate Tipo,
    int CodigoQr,
    string Nome,
    int QtdQuestoes,
    int QtdAlternativas,
    string VersaoTxt,
    SituacaoTemplate Situacao,
    bool TemMaster,
    long? LayoutPublicadoId);

/// <param name="Id">Id interno da versão (o que a prova fixa).</param>
/// <param name="Chave">Chave para o <c>ILayoutRepository</c> do motor: <c>{clienteId:N}/{layoutVersaoId:N}</c>.</param>
public sealed record LayoutRef(long Id, Guid PublicId, long TemplateId, int Versao, string Chave, int Largura, int Altura);

public sealed record PosicaoRef(CampoDoCartao Campo, int X, int Y, int Largura, int Altura, int TamanhoFonte);

/// <summary>O que é preciso para imprimir um cartão. As posições vêm completas (as cinco, com os padrões).</summary>
public sealed record ModeloDeCartao(string ArquivoMaster, LayoutRef Layout, IReadOnlyList<PosicaoRef> Posicoes);

/// <summary>Valores gravados; <c>null</c> mantém o padrão do motor. <paramref name="Id"/> nulo = versão 0.</summary>
public sealed record CalibracaoRef(
    long? Id,
    int Versao,
    decimal? LimiarMarcada,
    decimal? LimiarDuvidoso,
    decimal? RazaoRasura,
    int? NivelTintaSolida,
    bool? DetectarMarcaForaDaBolha);

/// <summary>O que os outros módulos leem dos templates, sempre no cliente ativo.</summary>
public interface IConsultaTemplates
{
    Task<TemplateRef?> TemplateAsync(Guid publicId, CancellationToken ct);

    Task<TemplateRef?> TemplatePorIdAsync(long id, CancellationToken ct);

    Task<TemplateRef?> TemplatePorCodigoQrAsync(int codigoQr, CancellationToken ct);

    Task<LayoutRef?> LayoutAsync(long layoutId, CancellationToken ct);

    /// <summary>Master e posições do template com o layout pedido; 409 <c>estado-invalido</c> sem master.</summary>
    Task<ModeloDeCartao> ModeloDeCartaoAsync(long templateId, long layoutId, CancellationToken ct);

    Task<CalibracaoRef> CalibracaoAtualAsync(long templateId, CancellationToken ct);
}
