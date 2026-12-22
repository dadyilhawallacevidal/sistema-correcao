using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Infra.Arquivos;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Arquivos;

public class ArmazenamentoEmDiscoTestes : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("sc-arquivos-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ArmazenamentoEmDisco Armazenamento => new(Options.Create(new OpcoesArmazenamento { Caminho = _raiz }));

    [Fact]
    public async Task SalvarAsync_DepoisDeLerEApagar_DeveRefletirOEstado()
    {
        await Armazenamento.SalvarAsync("empresas/abc/logo", new byte[] { 1, 2 }, Ct);
        Assert.Equal([1, 2], await Armazenamento.LerBytesAsync("empresas/abc/logo", Ct));

        await Armazenamento.ApagarAsync("empresas/abc/logo", Ct);

        Assert.Null(await Armazenamento.LerBytesAsync("empresas/abc/logo", Ct));
        Assert.Null(await Armazenamento.AbrirAsync("empresas/abc/logo", Ct));
    }

    [Fact]
    public async Task SalvarAsync_ComExtensao_DeveInformarTipoTamanhoEHash()
    {
        var chave = ChaveArquivo.Nova(Guid.CreateVersion7(), "lotes", "pdf");

        var salvo = await Armazenamento.SalvarAsync(chave, "abc"u8.ToArray(), Ct);

        Assert.Equal("application/pdf", salvo.TipoConteudo);
        Assert.Equal(3, salvo.Tamanho);
        Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", salvo.Sha256);
        await using var aberto = await Armazenamento.AbrirAsync(chave, Ct);
        Assert.Equal((3, "application/pdf"), (aberto!.Tamanho, aberto.TipoConteudo));
    }

    [Fact]
    public async Task SalvarAsync_ComChaveExistente_DeveSubstituirSemDeixarTemporario()
    {
        await Armazenamento.SalvarAsync("clientes/a/x/y.png", new byte[] { 1 }, Ct);
        await Armazenamento.SalvarAsync("clientes/a/x/y.png", new byte[] { 2 }, Ct);

        Assert.Equal([2], await Armazenamento.LerBytesAsync("clientes/a/x/y.png", Ct));
        Assert.Single(Directory.GetFiles(Path.Combine(_raiz, "clientes", "a", "x")));
    }

    [Theory]
    [InlineData("../fora")]
    [InlineData("empresas/../../fora")]
    [InlineData("empresas/..")]
    [InlineData("/etc/passwd")]
    [InlineData("a\\b")]
    [InlineData("a/.oculto")]
    [InlineData("a.b/c")]
    public async Task SalvarAsync_ComChaveForaDoPadrao_DeveRecusar(string chave)
        => await Assert.ThrowsAsync<ArgumentException>(() => Armazenamento.SalvarAsync(chave, new byte[] { 1 }, Ct));

    [Fact]
    public async Task EstaDisponivelAsync_ComPastaGravavel_DeveSerVerdadeiro()
        => Assert.True(await Armazenamento.EstaDisponivelAsync(Ct));

    public void Dispose()
    {
        Directory.Delete(_raiz, recursive: true);
        GC.SuppressFinalize(this);
    }
}
