using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>As chaves e o armazenamento das imagens do desenho (data-model da 002, "Arquivos").</summary>
public sealed class ImagensDoDesenhoTestes
{
    private static readonly Guid Cliente = Falsos.Cliente;
    private static readonly Guid Origem = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Destino = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid Um = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Dois = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly ArquivosEmMemoria _arquivos = new();

    private Task Gravar(Guid template, Guid imagem, int largura, int altura)
        => ImagensDoDesenhoHelper.GravarAsync(_arquivos, Cliente, template, imagem, Imagens.Png(largura, altura), Ct);

    [Fact]
    public async Task GravarAsync_DeveUsarAChaveDoRepositorioDoTemplate()
    {
        await Gravar(Origem, Um, 4, 2);

        Assert.Equal(
            $"clientes/{Cliente}/templates/{Origem}/desenho/imagens/{Um:N}.png", Assert.Single(_arquivos.Gravados.Keys));
    }

    [Fact]
    public async Task LerDoTemplateAsync_DeveTrazerAsDimensoesEOmitirAsAusentes()
    {
        await Gravar(Origem, Um, 40, 20);

        var imagens = await ImagensDoDesenhoHelper.LerDoTemplateAsync(_arquivos, Cliente, Origem, [Um, Dois, Um], Ct);

        var lida = Assert.Single(imagens.PorId);
        Assert.Equal(Um, lida.Key);
        Assert.Equal((40, 20), (lida.Value.Largura, lida.Value.Altura));
        Assert.Null(imagens.De(Dois));
    }

    [Fact]
    public async Task CopiarParaAVersaoAsync_DeveGravarAFotoImutavelEDevolverOQueCopiou()
    {
        await Gravar(Origem, Um, 4, 4);

        var copiadas = await ImagensDoDesenhoHelper.CopiarParaAVersaoAsync(_arquivos, Cliente, Origem, 3, [Um, Dois], Ct);

        Assert.Equal([Um], copiadas.PorId.Keys);
        Assert.Contains($"clientes/{Cliente}/templates/{Origem}/layouts/v3/img-{Um:N}.png", _arquivos.Gravados.Keys);

        // A foto não depende do repositório do template.
        await ImagensDoDesenhoHelper.ApagarAsync(_arquivos, Cliente, Origem, [Um], Ct);
        var daVersao = await ImagensDoDesenhoHelper.LerDaVersaoAsync(_arquivos, Cliente, Origem, 3, [Um], Ct);
        Assert.NotNull(daVersao.De(Um));
    }

    [Fact]
    public async Task CopiarEntreTemplatesAsync_SemColisao_DeveManterOImagemId()
    {
        await Gravar(Origem, Um, 4, 2);

        var copiadas = await ImagensDoDesenhoHelper.CopiarEntreTemplatesAsync(
            _arquivos, Cliente, Origem, Destino, [Um, Dois], new HashSet<Guid>(), Ct);

        var copiada = Assert.Single(copiadas);
        Assert.Equal((Um, Um, 4, 2), (copiada.Original, copiada.ImagemId, copiada.Largura, copiada.Altura));
        Assert.Equal(Imagens.Png(4, 2).Length, copiada.Bytes);
        Assert.Contains($"clientes/{Cliente}/templates/{Destino}/desenho/imagens/{Um:N}.png", _arquivos.Gravados.Keys);
    }

    [Fact]
    public async Task CopiarEntreTemplatesAsync_ComImagemIdJaNoDestino_DeveGerarOutro()
    {
        await Gravar(Origem, Um, 4, 2);
        await Gravar(Destino, Um, 8, 8);

        var copiada = Assert.Single(await ImagensDoDesenhoHelper.CopiarEntreTemplatesAsync(
            _arquivos, Cliente, Origem, Destino, [Um], new HashSet<Guid> { Um }, Ct));

        Assert.Equal(Um, copiada.Original);
        Assert.NotEqual(Um, copiada.ImagemId);
        var destino = await ImagensDoDesenhoHelper.LerDoTemplateAsync(_arquivos, Cliente, Destino, [Um, copiada.ImagemId], Ct);
        Assert.Equal(8, destino.De(Um)!.Largura);
        Assert.Equal(4, destino.De(copiada.ImagemId)!.Largura);
    }

    [Fact]
    public async Task CopiarDaVersaoAsync_DeveRecolocarNoRepositorioDoTemplate()
    {
        await Gravar(Origem, Um, 4, 2);
        await ImagensDoDesenhoHelper.CopiarParaAVersaoAsync(_arquivos, Cliente, Origem, 1, [Um], Ct);
        await ImagensDoDesenhoHelper.ApagarAsync(_arquivos, Cliente, Origem, [Um], Ct);

        var copiada = Assert.Single(
            await ImagensDoDesenhoHelper.CopiarDaVersaoAsync(_arquivos, Cliente, Origem, 1, [Um], Ct));

        Assert.Equal(Um, copiada.ImagemId);
        Assert.NotNull((await ImagensDoDesenhoHelper.LerDoTemplateAsync(_arquivos, Cliente, Origem, [Um], Ct)).De(Um));
    }
}
