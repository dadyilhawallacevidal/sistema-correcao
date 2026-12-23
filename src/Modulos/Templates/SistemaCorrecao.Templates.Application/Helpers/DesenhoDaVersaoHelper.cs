using System.Text;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>A foto do desenho guardada com a versão (<c>layouts/v{n}/desenho.json</c>).</summary>
public static class DesenhoDaVersaoHelper
{
    /// <summary>Nulo quando a foto não existe.</summary>
    public static async Task<DocumentoDesenho?> LerAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, int versao, CancellationToken ct)
        => await armazenamento.LerBytesAsync(ChavesDeTemplateHelper.Desenho(cliente, template, versao), ct) is { } json
            ? EsquemaDoDesenho.Desserializar(Encoding.UTF8.GetString(json))
            : null;
}
