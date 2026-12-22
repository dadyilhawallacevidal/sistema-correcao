using System.Text;
using Microsoft.AspNetCore.Http;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Web;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Compartilhado;

public class LeitorDeFormularioTestes
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<HttpRequest> Requisicao(Action<MultipartFormDataContent> montar)
    {
        var corpo = new MultipartFormDataContent();
        montar(corpo);
        var http = new DefaultHttpContext();
        http.Request.ContentType = corpo.Headers.ContentType!.ToString();
        var destino = new MemoryStream();
        await corpo.CopyToAsync(destino, Ct);
        destino.Position = 0;
        http.Request.Body = destino;
        return http.Request;
    }

    private static ByteArrayContent Bytes(string texto) => new(Encoding.UTF8.GetBytes(texto));

    [Fact]
    public async Task LerAsync_DeveDevolverCamposEArquivos()
    {
        var request = await Requisicao(c =>
        {
            c.Add(new StringContent(" 2027 "), "anoLetivo");
            c.Add(Bytes("um"), "arquivos", "../../a.pdf");
            c.Add(Bytes("dois"), "arquivos", "b.pdf");
            c.Add(Bytes("ignorado"), "outra", "c.pdf");
        });

        await using var formulario = await LeitorDeFormulario.LerAsync(request, new("arquivos", 10, 20, 5), Ct);

        Assert.Equal("2027", formulario.Campo("anoLetivo"));
        Assert.Null(formulario.Campo("ausente"));
        Assert.Equal(["a.pdf", "b.pdf"], formulario.Arquivos.Select(a => a.Nome));
        using var leitor = new StreamReader(formulario.Arquivos[1].Abrir(), leaveOpen: true);
        Assert.Equal("dois", await leitor.ReadToEndAsync(Ct));
    }

    [Fact]
    public async Task LerAsync_ArquivoAcimaDoLimite_Responde413_OuMarcaQuandoTolerado()
    {
        static Task<HttpRequest> Grande() => Requisicao(c =>
        {
            c.Add(Bytes(new string('x', 30)), "arquivos", "grande.pdf");
            c.Add(Bytes("ok"), "arquivos", "ok.pdf");
        });

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            async () => await LeitorDeFormulario.LerAsync(await Grande(), new("arquivos", 10, 100, 5), Ct));
        Assert.Equal(413, erro.Status);

        await using var formulario = await LeitorDeFormulario.LerAsync(
            await Grande(), new("arquivos", 10, 100, 5, ToleraArquivoGrande: true), Ct);
        Assert.Equal([true, false], formulario.Arquivos.Select(a => a.Excedido));
    }

    [Theory]
    [InlineData(10, 3, 5, 413)]
    [InlineData(10, 100, 1, 400)]
    public async Task LerAsync_AcimaDoTotalOuDaQuantidade_DeveRecusar(long porArquivo, long total, int maximo, int status)
    {
        var request = await Requisicao(c =>
        {
            c.Add(Bytes("um"), "arquivos", "a.pdf");
            c.Add(Bytes("dois"), "arquivos", "b.pdf");
        });

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            async () => await LeitorDeFormulario.LerAsync(request, new("arquivos", porArquivo, total, maximo), Ct));

        Assert.Equal(status, erro.Status);
    }

    [Fact]
    public async Task LerAsync_SemMultipart_Responde415()
    {
        var http = new DefaultHttpContext();
        http.Request.ContentType = "application/json";

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            async () => await LeitorDeFormulario.LerAsync(http.Request, new("arquivo", 10, 10), Ct));

        Assert.Equal(415, erro.Status);
    }
}
