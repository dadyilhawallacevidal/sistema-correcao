using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>As chaves e o armazenamento das imagens do desenho (data-model da 002, "Arquivos").</summary>
public sealed class ImagensDoDesenhoTestes
{
    private static readonly Guid Cliente = Falsos.Cliente;
    private static readonly Guid Origem = Guid.Parse("22222222-2222-2222-2222-222222222222");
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
}
