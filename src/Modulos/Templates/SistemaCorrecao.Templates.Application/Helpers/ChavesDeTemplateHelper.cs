using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>Chaves no armazenamento (contrato, 1.6).</summary>
public static class ChavesDeTemplateHelper
{
    public static string Master(Guid cliente, Guid template) => ChaveArquivo.Do(cliente, "templates", template, "master.png");

    public static string Layout(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "layout.json");

    public static string Referencia(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "ref.png");

    public static string Previa(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "previa.png");

    /// <summary>Foto do desenho usada na geração (torna o job repetível).</summary>
    public static string Desenho(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "desenho.json");

    /// <summary>Foto do perfil validado ao renderizar: o cadastro pode mudar antes de o job rodar.</summary>
    public static string Perfil(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "perfil.json");

    public static string MasterDaVersao(Guid cliente, Guid template, int versao)
        => DaVersao(cliente, template, versao, "master.png");

    /// <summary>Foto do logo usado no desenho; a extensão segue o tipo (dela sai o tipo de conteúdo).</summary>
    public static string Logo(Guid cliente, Guid template, int versao, DonoDoLogo dono, string extensao)
        => DaVersao(cliente, template, versao, $"logo-{(dono == DonoDoLogo.Cliente ? "cliente" : "empresa")}.{extensao}");

    /// <summary>Uma imagem do repositório do template.</summary>
    public static string Imagem(Guid cliente, Guid template, Guid imagemId)
        => ChaveArquivo.Do(cliente, "templates", template, "desenho", "imagens", $"{imagemId:N}.png");

    /// <summary>A foto de uma imagem usada na geração, ao lado do <c>desenho.json</c>.</summary>
    public static string ImagemDaVersao(Guid cliente, Guid template, int versao, Guid imagemId)
        => DaVersao(cliente, template, versao, $"img-{imagemId:N}.png");

    /// <summary>Chave do <c>ILayoutRepository</c> do motor (contrato, 6.2).</summary>
    public static string DoMotor(Guid cliente, Guid layout) => $"{cliente:N}/{layout:N}";

    private static string DaVersao(Guid cliente, Guid template, int versao, string arquivo)
        => ChaveArquivo.Do(cliente, "templates", template, "layouts", $"v{versao}", arquivo);
}
