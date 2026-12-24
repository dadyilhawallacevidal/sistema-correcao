using Microsoft.Extensions.Logging;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Templates.Application.Portas;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>Os arquivos das imagens do desenho (data-model da 002). As linhas da tabela são do chamador.</summary>
public static class ImagensDoDesenhoHelper
{
    public static Task GravarAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, Guid imagemId, ReadOnlyMemory<byte> png,
        CancellationToken ct)
        => armazenamento.SalvarAsync(ChavesDeTemplateHelper.Imagem(cliente, template, imagemId), png, ct);

    /// <summary>As que existem no repositório do template; as ausentes ficam fora do resultado.</summary>
    public static Task<ImagensDoDesenho> LerDoTemplateAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, IEnumerable<Guid> imagemIds,
        CancellationToken ct)
        => LerAsync(armazenamento, id => ChavesDeTemplateHelper.Imagem(cliente, template, id), imagemIds, ct);

    /// <summary>As da foto de uma versão gerada.</summary>
    public static Task<ImagensDoDesenho> LerDaVersaoAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, int versao, IEnumerable<Guid> imagemIds,
        CancellationToken ct)
        => LerAsync(
            armazenamento, id => ChavesDeTemplateHelper.ImagemDaVersao(cliente, template, versao, id), imagemIds, ct);

    /// <summary>Copia as existentes para a foto da versão e devolve o que copiou.</summary>
    public static async Task<ImagensDoDesenho> CopiarParaAVersaoAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, int versao, IEnumerable<Guid> imagemIds,
        CancellationToken ct)
    {
        var imagens = await LerDoTemplateAsync(armazenamento, cliente, template, imagemIds, ct);
        foreach (var (id, imagem) in imagens.PorId)
        {
            await armazenamento.SalvarAsync(
                ChavesDeTemplateHelper.ImagemDaVersao(cliente, template, versao, id), imagem.Conteudo, ct);
        }

        return imagens;
    }

    /// <summary>Apaga do repositório do template; as fotos das versões ficam.</summary>
    public static async Task ApagarAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, IEnumerable<Guid> imagemIds,
        CancellationToken ct)
    {
        foreach (var id in imagemIds)
        {
            await armazenamento.ApagarAsync(ChavesDeTemplateHelper.Imagem(cliente, template, id), ct);
        }
    }

    /// <summary>
    /// Para depois que a mudança já foi aplicada (ou ao desfazer uma que falhou): um arquivo que não sai vira órfão,
    /// com um aviso no log, e não muda a resposta.
    /// </summary>
    public static async Task ApagarSemFalharAsync(
        IArmazenamentoArquivos armazenamento, ILogger logger, Guid cliente, Guid template, IEnumerable<Guid> imagemIds)
    {
        foreach (var id in imagemIds)
        {
            try
            {
                await ApagarAsync(armazenamento, cliente, template, [id], CancellationToken.None);
            }
            catch (Exception erro)
            {
                logger.LogWarning(erro, "Imagem {ImagemId} do template {TemplateId} ficou no armazenamento.", id, template);
            }
        }
    }

    private static async Task<ImagensDoDesenho> LerAsync(
        IArmazenamentoArquivos armazenamento, Func<Guid, string> chave, IEnumerable<Guid> imagemIds, CancellationToken ct)
    {
        Dictionary<Guid, ImagemDoDesenho> imagens = [];
        foreach (var id in imagemIds.Distinct())
        {
            if (await armazenamento.LerBytesAsync(chave(id), ct) is { } png
                && ImagemHelper.DimensoesPng(png) is var (largura, altura))
            {
                imagens[id] = new ImagemDoDesenho(png, largura, altura);
            }
        }

        return new ImagensDoDesenho(imagens);
    }
}
