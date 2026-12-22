using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Portas;

/// <summary>O que pedir ao motor na extração.</summary>
/// <param name="Id">Gravado no layout (o código do QR).</param>
/// <param name="VersaoTxt">Versão do <c>.txt</c>: define flags, código de deficiência e modo de agrupamento.</param>
/// <param name="MinimoAlternativas">0 = padrão da versão.</param>
/// <param name="MinimoLinhasPorColuna">0 = padrão do motor.</param>
public sealed record PedidoDeExtracao(
    string Id, string VersaoTxt, int QtdAlternativas, Area Qr, int MinimoAlternativas, int MinimoLinhasPorColuna);

/// <summary>Layout pronto para gravar: o resumo, o documento do motor e a referência de alinhamento.</summary>
public sealed record LayoutGerado(ResumoLayout Resumo, string Json, byte[] Referencia);

/// <summary>Master na largura normalizada, em PNG.</summary>
public sealed record ImagemDeMaster(byte[] Png, int Largura, int Altura);

public sealed record LayoutEmbutido(int CodigoQr, string VersaoTxt, LayoutGerado Layout);

/// <summary>Isola o motor OMR (extração, prévia, geometria e layouts embutidos).</summary>
public interface IMotorDeLayout
{
    /// <exception cref="Compartilhado.Jobs.FalhaPermanenteException">A imagem não serve de referência.</exception>
    LayoutGerado Extrair(byte[] master, PedidoDeExtracao pedido);

    /// <summary>PNG colorido de 1240 px de largura, com o layout desenhado sobre a imagem (master ou referência).</summary>
    byte[] Previa(byte[] imagem, string layoutJson);

    /// <summary>Todas as bolhas (questões, flags e código de deficiência).</summary>
    IReadOnlyList<Circulo> Bolhas(string layoutJson);

    /// <exception cref="InvalidDataException">O PNG não pôde ser decodificado.</exception>
    ImagemDeMaster NormalizarMaster(byte[] png);

    /// <summary>Layouts embutidos do conjunto (<c>semed-manaus</c> etc.), por código; vazio se desconhecido.</summary>
    IReadOnlyList<LayoutEmbutido> Embutidos(string conjunto);
}

public sealed record ClienteAtual(Guid PublicId, string Slug);

/// <summary>Id público e slug do cliente ativo (as chaves de arquivo usam o id público).</summary>
public interface IClienteDoContexto
{
    Task<ClienteAtual> ObterAsync(CancellationToken ct);
}

/// <summary>Masters em branco de um diretório configurado, para a carga inicial.</summary>
public interface IOrigemDosMasters
{
    /// <summary>Nulo quando não há arquivo.</summary>
    Task<byte[]?> LerAsync(string conjunto, int codigoQr, CancellationToken ct);
}
