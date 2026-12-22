using SistemaCorrecao.Compartilhado.Arquivos;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>Chaves no armazenamento (contrato, 1.6).</summary>
public static class ChavesDeTemplateHelper
{
    public static string Master(Guid cliente, Guid template) => ChaveArquivo.Do(cliente, "templates", template, "master.png");

    public static string Layout(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "layout.json");

    public static string Referencia(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "ref.png");

    public static string Previa(Guid cliente, Guid template, int versao) => DaVersao(cliente, template, versao, "previa.png");

    /// <summary>Chave do <c>ILayoutRepository</c> do motor (contrato, 6.2).</summary>
    public static string DoMotor(Guid cliente, Guid layout) => $"{cliente:N}/{layout:N}";

    private static string DaVersao(Guid cliente, Guid template, int versao, string arquivo)
        => ChaveArquivo.Do(cliente, "templates", template, "layouts", $"v{versao}", arquivo);
}
