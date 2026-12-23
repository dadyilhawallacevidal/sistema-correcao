using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Portas;

/// <summary>Um logo que o desenho sabe usar.</summary>
/// <param name="Tipo">Tipo de conteúdo: <c>image/png</c> ou <c>image/jpeg</c> (dele sai a extensão do arquivo).</param>
public sealed record ImagemDeLogo(byte[] Conteudo, string Tipo);

/// <summary>Os logos à disposição do desenho; ausente = o dono não tem logo em PNG ou JPEG.</summary>
public sealed record LogosDoDesenho(ImagemDeLogo? Cliente = null, ImagemDeLogo? Empresa = null)
{
    public static LogosDoDesenho Nenhum { get; } = new();

    public ImagemDeLogo? De(DonoDoLogo dono) => dono == DonoDoLogo.Cliente ? Cliente : Empresa;
}

/// <summary>Master desenhado, em PNG em tons de cinza, com os avisos do desenho (<c>texto-cortado</c>).</summary>
public sealed record MasterDesenhado(byte[] Png, int Largura, int Altura, IReadOnlyList<AvisoDeLayout> Avisos);

/// <summary>Desenha o cartão do documento (o que o servidor imprime) e mede os textos.</summary>
public interface IDesenhistaDeMaster
{
    /// <param name="largura">
    /// Largura da imagem em pixels; a altura acompanha a proporção da página. A padrão é a do master (2480).
    /// </param>
    MasterDesenhado Desenhar(
        DocumentoDesenho documento,
        PerfilDeVersao perfil,
        LogosDoDesenho logos,
        int largura = RegrasTemplate.LarguraNormalizada);

    /// <summary>
    /// Caixas de glifos, por linha, de cada <c>Texto</c> e <c>CaixaDeTexto</c>, por id do elemento; com
    /// <paramref name="logos"/>, também a caixa ajustada de cada logo disponível (para
    /// <c>ValidadorDeDesenho</c> e <c>ConferenciaDoDesenho</c>).
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlyList<Area>> MedirTextos(
        DocumentoDesenho documento, LogosDoDesenho? logos = null);
}

/// <summary>O que o desenho precisa do motor OMR.</summary>
public interface IMotorDeDesenho
{
    /// <summary><c>layout.json</c> do motor (master 2480 × 3508) a partir da geometria do desenho.</summary>
    /// <param name="id">Gravado no layout (o código do QR).</param>
    /// <param name="versaoTxt">Versão efetiva do <c>.txt</c>.</param>
    string SerializarLayout(string id, string versaoTxt, GeometriaGerada geometria);

    /// <summary>A geometria de um <c>layout.json</c>, escalada para 2480 de largura.</summary>
    /// <exception cref="InvalidDataException">O JSON não é um layout.</exception>
    GeometriaGerada LerGeometria(string layoutJson);

    /// <summary>Referência de alinhamento do master (o <c>ref.png</c>).</summary>
    byte[] GerarReferencia(byte[] master);

    /// <summary>Anéis de bolha do master, sem agrupar, em pontos do master normalizado.</summary>
    IReadOnlyList<Circulo> DetectarBolhas(byte[] master);

    /// <summary>
    /// A regra <c>agrupamento</c>: o agrupamento do motor sobre as bolhas de questões tem de devolver as questões do
    /// desenho. Nulo = sem problema.
    /// </summary>
    ProblemaDeDesenho? VerificarAgrupamento(DocumentoDesenho documento, int qtdAlternativas);

    /// <summary>Número de questões que o agrupamento reconhece nos anéis; nulo quando ele falha.</summary>
    int? ContarQuestoes(IReadOnlyList<Circulo> aneis, int qtdAlternativas, int minimoLinhasPorColuna);
}

/// <summary>Logos cadastrados no cliente e na empresa dele, do cliente ativo.</summary>
public interface ILogosDoCliente
{
    /// <summary>Nulo sem logo ou quando ele não é PNG nem JPEG (SVG não é desenhado no servidor).</summary>
    Task<ImagemDeLogo?> ObterAsync(DonoDoLogo dono, CancellationToken ct);
}
