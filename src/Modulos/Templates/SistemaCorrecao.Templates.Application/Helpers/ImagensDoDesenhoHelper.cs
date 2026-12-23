using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Templates.Application.Portas;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>Uma imagem copiada de outro lugar para o repositório de um template.</summary>
/// <param name="Original">O <c>imagemId</c> que o documento copiado usa.</param>
/// <param name="ImagemId">O do destino; difere do original quando ele já existia lá.</param>
public sealed record ImagemCopiada(Guid Original, Guid ImagemId, int Largura, int Altura, long Bytes);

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

    /// <summary>
    /// Cópia do desenho de outro template: mantém o <c>imagemId</c>, salvo quando ele já existe no destino
    /// (<paramref name="ocupados"/>), e então gera outro, que o chamador reescreve no documento copiado.
    /// </summary>
    public static async Task<IReadOnlyList<ImagemCopiada>> CopiarEntreTemplatesAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid origem, Guid destino, IEnumerable<Guid> imagemIds,
        IReadOnlySet<Guid> ocupados, CancellationToken ct)
        => await CopiarAsync(
            armazenamento, cliente, destino,
            await LerDoTemplateAsync(armazenamento, cliente, origem, imagemIds, ct), ocupados, ct);

    /// <summary>Restauração da foto de uma versão do próprio template: o <c>imagemId</c> é a mesma imagem.</summary>
    public static async Task<IReadOnlyList<ImagemCopiada>> CopiarDaVersaoAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid template, int versao, IEnumerable<Guid> imagemIds,
        CancellationToken ct)
        => await CopiarAsync(
            armazenamento, cliente, template,
            await LerDaVersaoAsync(armazenamento, cliente, template, versao, imagemIds, ct),
            new HashSet<Guid>(), ct);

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

    private static async Task<IReadOnlyList<ImagemCopiada>> CopiarAsync(
        IArmazenamentoArquivos armazenamento, Guid cliente, Guid destino, ImagensDoDesenho imagens,
        IReadOnlySet<Guid> ocupados, CancellationToken ct)
    {
        List<ImagemCopiada> copiadas = [];
        foreach (var (original, imagem) in imagens.PorId)
        {
            var id = ocupados.Contains(original) ? Guid.NewGuid() : original;
            await GravarAsync(armazenamento, cliente, destino, id, imagem.Conteudo, ct);
            copiadas.Add(new ImagemCopiada(original, id, imagem.Largura, imagem.Altura, imagem.Conteudo.Length));
        }

        return copiadas;
    }
}
