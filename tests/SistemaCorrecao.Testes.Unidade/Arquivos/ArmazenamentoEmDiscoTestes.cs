using Microsoft.Extensions.Options;
using SistemaCorrecao.Infra.Arquivos;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Arquivos;

public class ArmazenamentoEmDiscoTestes : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("sc-arquivos-").FullName;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ArmazenamentoEmDisco Armazenamento => new(Options.Create(new OpcoesArmazenamento { Caminho = _raiz }));

    [Fact]
    public async Task GravarAsync_DepoisDeLerEExcluir_DeveRefletirOEstado()
    {
        await Armazenamento.GravarAsync("empresas/abc/logo", new byte[] { 1, 2 }, Ct);
        Assert.Equal([1, 2], await Armazenamento.LerAsync("empresas/abc/logo", Ct));

        await Armazenamento.ExcluirAsync("empresas/abc/logo", Ct);

        Assert.Null(await Armazenamento.LerAsync("empresas/abc/logo", Ct));
    }

    [Theory]
    [InlineData("../fora")]
    [InlineData("empresas/../../fora")]
    [InlineData("/etc/passwd")]
    [InlineData("a\\b")]
    public async Task GravarAsync_ComChaveQueEscapaDaRaiz_DeveRecusar(string chave)
        => await Assert.ThrowsAsync<ArgumentException>(() => Armazenamento.GravarAsync(chave, new byte[] { 1 }, Ct));

    [Fact]
    public async Task EstaDisponivelAsync_ComPastaGravavel_DeveSerVerdadeiro()
        => Assert.True(await Armazenamento.EstaDisponivelAsync(Ct));

    public void Dispose()
    {
        Directory.Delete(_raiz, recursive: true);
        GC.SuppressFinalize(this);
    }
}
