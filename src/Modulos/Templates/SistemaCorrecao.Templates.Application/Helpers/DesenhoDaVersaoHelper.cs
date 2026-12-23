using System.Text;
using System.Text.Json;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>A foto guardada com a versão desenhada (<c>layouts/v{n}/desenho.json</c> e <c>perfil.json</c>).</summary>
public static class DesenhoDaVersaoHelper
{
    /// <summary>Nulo quando a foto não existe.</summary>
    public static async Task<DocumentoDesenho?> LerAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, int versao, CancellationToken ct)
        => await armazenamento.LerBytesAsync(ChavesDeTemplateHelper.Desenho(cliente, template, versao), ct) is { } json
            ? EsquemaDoDesenho.Desserializar(Encoding.UTF8.GetString(json))
            : null;

    public static byte[] SerializarPerfil(PerfilDeVersao perfil) => JsonSerializer.SerializeToUtf8Bytes(perfil);

    /// <summary>O perfil validado ao renderizar; nulo quando a foto não existe.</summary>
    public static async Task<PerfilDeVersao?> LerPerfilAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, int versao, CancellationToken ct)
        => await armazenamento.LerBytesAsync(ChavesDeTemplateHelper.Perfil(cliente, template, versao), ct) is { } json
            ? JsonSerializer.Deserialize<PerfilDeVersao>(json)
            : null;
}
