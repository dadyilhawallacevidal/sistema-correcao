using OmrEngine.Contracts;
using OmrEngine.Imaging;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application;

/// <summary>Limites do envio (contrato, item 50), na seção <c>Leitura</c> da configuração.</summary>
public sealed class LimitesDeEnvio
{
    public const string Secao = "Leitura";

    public long TamanhoMaximoPorArquivo { get; set; } = 100 * 1024 * 1024;

    /// <summary>O nginx aceita 220 MB; o contrato prevê 500 MB.</summary>
    public long TamanhoMaximoTotal { get; set; } = 200 * 1024 * 1024;

    public int ArquivosMaximos { get; set; } = 20;

    public int PaginasMaximas { get; set; } = 2000;

    /// <summary>Maior lado de uma página, em pontos (1/72 pol.).</summary>
    public double LadoMaximoDaPagina { get; set; } = 2000;
}

public sealed record DocumentoPdf(int Paginas, double MaiorLado);

/// <summary>O que a leitura faz com PDF e imagem (PDFium e OpenCV ficam na infraestrutura).</summary>
public interface IImagensDeCartao
{
    /// <summary>Nulo quando o conteúdo não é um PDF que abre (corrompido ou com senha).</summary>
    DocumentoPdf? Inspecionar(Stream pdf);

    /// <summary>
    /// Uma imagem PNG por página, em ordem, a 200 dpi em tons de cinza, sob demanda. A página que não renderiza
    /// vem nula, sem interromper as seguintes.
    /// </summary>
    /// <exception cref="InvalidDataException">O PDF não abre.</exception>
    IEnumerable<byte[]?> Paginas(byte[] pdf);

    /// <summary>QR da página inteira ou, falhando, do quadrante superior esquerdo.</summary>
    string? LerQr(byte[] png);

    byte[] Recortar(byte[] png, Regiao regiao, int ampliacao);
}

/// <summary>O motor de leitura, com um leitor por combinação de calibração.</summary>
public interface ILeitorDeCartoes
{
    string VersaoDoMotor { get; }

    Task<LeituraCartao> LerAsync(byte[] imagem, TemplateLayout layout, OpcoesLeitura opcoes, CancellationToken ct);

    /// <summary>A página no espaço do layout: é sobre ela que as regiões são desenhadas.</summary>
    byte[] Alinhar(byte[] imagem, TemplateLayout layout, LeituraCartao leitura);
}

/// <summary>Um arquivo recebido no envio.</summary>
/// <param name="Excedido">Passou do limite por arquivo: o conteúdo não foi aceito.</param>
public sealed record ArquivoDoEnvio(string Nome, long Tamanho, bool Excedido, Func<Stream> Abrir);

public sealed record NovoEnvio(Guid? SimuladoId, string? Descricao, IReadOnlyList<ArquivoDoEnvio> Arquivos);

public sealed record ImagemDeCartao(byte[] Png, string Nome);

public interface ILoteService
{
    Task<LoteEnviado> EnviarAsync(NovoEnvio envio, CancellationToken ct);

    Task<ResultadoPaginado<LoteItem>> ListarAsync(FiltroDeLotesRequest filtro, CancellationToken ct);

    Task<LoteDetalhe> ObterAsync(Guid id, CancellationToken ct);

    Task<LoteReprocessado> ReprocessarAsync(Guid id, ReprocessarLoteRequest request, CancellationToken ct);
}

public interface ICartaoService
{
    Task<ResultadoPaginado<CartaoItem>> ListarAsync(FiltroDeCartoesRequest filtro, CancellationToken ct);

    Task<CartaoDetalhe> ObterAsync(Guid id, CancellationToken ct);

    Task<ImagemDeCartao> ImagemAsync(Guid id, TipoDeImagem tipo, CancellationToken ct);

    Task<ImagemDeCartao> RecorteAsync(Guid id, int numero, CancellationToken ct);
}

public interface IRevisaoService
{
    /// <summary>Nulo = fila vazia.</summary>
    Task<ProximoDaRevisao?> ProximoAsync(FiltroDeRevisaoRequest filtro, CancellationToken ct);

    Task<DecisaoResposta> DecidirAsync(Guid id, int numero, DecisaoRequest request, CancellationToken ct);

    Task<FlagsResposta> DecidirFlagsAsync(Guid id, FlagsRequest request, CancellationToken ct);

    Task<CartaoAceito> ConfirmarAsync(Guid id, VersaoRequest request, CancellationToken ct);
}

public interface IAcaoDeCartaoService
{
    Task<CartaoAceito> IdentificarAsync(Guid id, IdentificarRequest request, CancellationToken ct);

    Task<CartaoDescartado> DescartarAsync(Guid id, DescartarRequest request, CancellationToken ct);

    Task<TornarValidoResposta> TornarValidoAsync(Guid id, VersaoRequest request, CancellationToken ct);

    Task<CartaoReprocessado> ReprocessarAsync(Guid id, ReprocessarCartaoRequest request, CancellationToken ct);
}

public interface IAlertaService
{
    Task<ResultadoPaginado<AlertaItem>> ListarAsync(FiltroDeAlertasRequest filtro, CancellationToken ct);

    Task<ResumoDeAlertas> ResumoAsync(FiltroDoResumoRequest filtro, CancellationToken ct);
}

/// <summary>Identifica o aluno e lê um cartão em <c>Processando</c>, gravando tudo o que descobrir.</summary>
public interface IProcessamentoDeCartao
{
    Task ProcessarAsync(Cartao cartao, CancellationToken ct);

    /// <summary>
    /// Cartão já identificado de um simulado que saiu de aplicação não é relido nem perde a validade: volta ao
    /// estado que tinha, só com o alerta.
    /// </summary>
    /// <returns>Falso quando não é esse o caso, e nada muda.</returns>
    Task<bool> ManterSeForaDeAplicacaoAsync(Cartao cartao, CancellationToken ct);
}
