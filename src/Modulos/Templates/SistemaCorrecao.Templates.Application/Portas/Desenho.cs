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

/// <summary>Uma imagem do repositório do template, já em PNG, orientada e com o lado limitado.</summary>
public sealed record ImagemDoDesenho(byte[] Conteudo, int Largura, int Altura);

/// <summary>As imagens à disposição do desenho, pelo <c>imagemId</c>; a ausente não tem entrada.</summary>
public sealed record ImagensDoDesenho(IReadOnlyDictionary<Guid, ImagemDoDesenho> PorId)
{
    public static ImagensDoDesenho Nenhuma { get; } = new(new Dictionary<Guid, ImagemDoDesenho>());

    public ImagemDoDesenho? De(Guid imagemId) => PorId.GetValueOrDefault(imagemId);
}

/// <summary>O que o OCR leu numa região; a confiança é a média das palavras, de 0 a 100.</summary>
public sealed record TextoReconhecido(string Texto, double ConfiancaMedia);

/// <summary>O programa de reconhecimento de texto não está instalado (a importação segue só com imagens).</summary>
public sealed class ReconhecedorIndisponivelException(string mensagem, Exception? causa = null)
    : Exception(mensagem, causa);

/// <summary>Reconhecimento de texto de um recorte do master.</summary>
public interface IReconhecedorDeTexto
{
    /// <param name="png">O recorte, em PNG.</param>
    /// <returns>Nulo quando nada foi reconhecido.</returns>
    /// <exception cref="ReconhecedorIndisponivelException">O programa não está disponível.</exception>
    Task<TextoReconhecido?> ReconhecerAsync(byte[] png, CancellationToken ct);
}

/// <summary>Um recorte do master que virou componente <c>Imagem</c>, com o <c>imagemId</c> que o documento usa.</summary>
public sealed record RecorteRecuperado(Guid ImagemId, ImagemDoDesenho Imagem);

/// <summary>Quantos componentes a recuperação produziu e quantas regiões ela descartou.</summary>
public sealed record ContagemRecuperada(int Textos, int Imagens, int Linhas, int Retangulos, int Ignorados);

/// <summary>Aviso de uma importação (só na resposta), com os códigos do contrato <c>api-desenho-v2</c>.</summary>
public sealed record AvisoDeImportacao(string Codigo, string Mensagem)
{
    public static AvisoDeImportacao OcrIndisponivel { get; } = new(
        "ocr-indisponivel", "O reconhecimento de texto não está disponível: os textos vieram como imagem.");

    public static AvisoDeImportacao OcrIncompleto { get; } = new(
        "ocr-incompleto", "Não deu tempo de reconhecer todo o texto: parte dele veio como imagem.");

    public static AvisoDeImportacao RegioesExcedentes { get; } = new(
        "regioes-excedentes", "O cartão tem regiões demais: as menores ficaram de fora.");

    public static AvisoDeImportacao LimiteImagens { get; } = new(
        "limite-imagens", "O limite de imagens do template foi atingido: ficaram as maiores.");

    public static AvisoDeImportacao ConteudoDescartado { get; } = new(
        "conteudo-descartado", "Parte do conteúdo recuperado passou dos limites do desenho e foi cortada ou descartada.");

    public static AvisoDeImportacao RecuperacaoFalhou { get; } = new(
        "recuperacao-falhou", "Não foi possível recuperar o conteúdo do cartão: veio só a geometria.");

    public static AvisoDeImportacao MasterIndisponivel { get; } = new(
        "master-indisponivel", "O template de origem não tem master: o conteúdo não foi recuperado.");

    public static AvisoDeImportacao MasterDiferente { get; } = new(
        "master-diferente",
        "O master atual não corresponde a esta versão. Extraia e publique uma versão a partir do master atual para "
        + "recuperar o conteúdo.");

    /// <summary>Informativo: o hash não respondeu, mas as bolhas do layout estão no master.</summary>
    public static AvisoDeImportacao MasterConferido { get; } = new(
        "master-conferido", "O master atual foi conferido pelas bolhas do layout.");

    public static AvisoDeImportacao PerfilAlterado { get; } = new(
        "perfil-alterado", "As flags ou o código de deficiência do cadastro mudaram desde esta versão: confira o desenho.");

    public static AvisoDeImportacao ImagemAusente { get; } = new(
        "imagem-ausente", "Uma imagem do desenho de origem não foi encontrada e ficou de fora.");
}

/// <summary>
/// Prazos da importação (research R10): o total, o da recuperação (estourou: só a geometria) e o do reconhecimento de
/// texto (estourou: o resto vira imagem).
/// </summary>
public sealed record PrazosDaImportacao(TimeSpan Total, TimeSpan Recuperacao, TimeSpan Ocr)
{
    public static PrazosDaImportacao Padrao { get; } =
        new(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(50), TimeSpan.FromSeconds(45));
}

/// <summary>A aparência lida no master para um componente de bolhas; o que não se aplica a ele fica no padrão.</summary>
public sealed record EstiloRecuperado(
    string CorBolha,
    bool LetraNaBolha = false,
    bool FundoCinza = false,
    string CorNumeracao = CorDoDesenho.Preto);

public sealed record ConteudoRecuperado(
    IReadOnlyList<ElementoDoDesenho> Elementos,
    IReadOnlyList<RecorteRecuperado> Recortes,
    ContagemRecuperada Contagem,
    IReadOnlyList<AvisoDeImportacao> Avisos)
{
    /// <summary>Rótulos lidos do master, pelo nome da flag; a flag ausente fica com o rótulo padrão.</summary>
    public IReadOnlyDictionary<string, string> Rotulos { get; init; } = new Dictionary<string, string>();

    /// <summary>A aparência das grades, quadros e código, pelo id do elemento convertido.</summary>
    public IReadOnlyDictionary<string, EstiloRecuperado> Estilos { get; init; } =
        new Dictionary<string, EstiloRecuperado>();
}

/// <summary>Recupera textos, imagens, linhas e retângulos de um master enviado como arquivo (melhor esforço).</summary>
public interface IRecuperadorDeConteudo
{
    /// <param name="master">O master normalizado (2480 de largura), em PNG colorido.</param>
    /// <param name="documentoConvertido">A geometria convertida: diz o que o documento já imprime.</param>
    /// <param name="geometria">A do layout de onde o documento saiu: as bolhas impressas no master.</param>
    /// <param name="vagasDeImagem">Quantos recortes o template ainda aceita.</param>
    Task<ConteudoRecuperado> RecuperarAsync(
        byte[] master, DocumentoDesenho documentoConvertido, GeometriaGerada geometria, int vagasDeImagem,
        CancellationToken ct);
}

/// <summary>Master desenhado, em PNG (tons de cinza; colorido quando o desenho usa cor), com os avisos do desenho (<c>texto-cortado</c>).</summary>
/// <param name="Referencia">
/// A imagem de onde sai a referência de alinhamento quando ela não pode ser o próprio master (bolhas coloridas ou fundo
/// cinza na numeração); nulo quando é o master.
/// </param>
public sealed record MasterDesenhado(
    byte[] Png, int Largura, int Altura, IReadOnlyList<AvisoDeLayout> Avisos, byte[]? Referencia = null);

/// <summary>Desenha o cartão do documento (o que o servidor imprime) e mede os textos.</summary>
public interface IDesenhistaDeMaster
{
    /// <param name="largura">
    /// Largura da imagem em pixels; a altura acompanha a proporção da página. A padrão é a do master (2480).
    /// </param>
    /// <param name="imagens">As do repositório usadas pelo desenho; a ausente sai como caixa vazia.</param>
    MasterDesenhado Desenhar(
        DocumentoDesenho documento,
        PerfilDeVersao perfil,
        LogosDoDesenho logos,
        int largura = RegrasTemplate.LarguraNormalizada,
        ImagensDoDesenho? imagens = null);

    /// <summary>
    /// Caixas de glifos (e do sublinhado), por linha, de cada <c>Texto</c> e <c>CaixaDeTexto</c>, por id do elemento;
    /// com <paramref name="logos"/> ou <paramref name="imagens"/>, também a caixa ajustada de cada logo ou imagem
    /// disponível (para <c>ValidadorDeDesenho</c> e <c>ConferenciaDoDesenho</c>).
    /// </summary>
    IReadOnlyDictionary<string, IReadOnlyList<Area>> MedirTextos(
        DocumentoDesenho documento, LogosDoDesenho? logos = null, ImagensDoDesenho? imagens = null);

    /// <summary>
    /// Percentil 5 do cinza (0 a 255) da camada composta de fundo e marca d'água, antes da limpeza e dos componentes;
    /// 255 sem fundo nem marca (entrada do <c>ValidadorDeDesenho</c>).
    /// </summary>
    int MedirFundo(DocumentoDesenho documento, ImagensDoDesenho? imagens = null);
}

/// <summary>Trata a imagem enviada: orienta, limita o lado e regrava em PNG sem metadados.</summary>
public interface ITratadorDeImagem
{
    /// <summary>Nulo quando não é uma imagem legível ou um lado passa de 4000 px.</summary>
    ImagemDoDesenho? Normalizar(byte[] conteudo);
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
