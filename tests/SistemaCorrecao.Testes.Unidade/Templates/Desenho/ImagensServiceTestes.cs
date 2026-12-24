using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using SkiaSharp;
using Xunit;
using ApoioDeImagens = SistemaCorrecao.Testes.Unidade.Apoio.Imagens;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>O repositório de imagens do template (contrato <c>api-desenho-v2</c>).</summary>
public sealed class ImagensServiceTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();
    private readonly IDesenhoLayoutRepositorio _desenhos = Substitute.For<IDesenhoLayoutRepositorio>();
    private readonly Template _template;

    public ImagensServiceTestes() => _template = _falsos.Com(DesenhosDeTeste.Template(), 5);

    private ImagensService Servico => new(
        _falsos.Acesso, _falsos.Imagens, _desenhos, _falsos.Arquivos, new TratadorDeImagem(), _falsos.Unidade,
        new TravasPorTemplate(), NullLogger<ImagensService>.Instance);

    [Fact]
    public async Task Enviar_PngValido_GravaArquivoLinhaEAudita()
    {
        var resposta = await Enviar(ApoioDeImagens.Png(40, 20));

        var linha = Assert.Single(_falsos.Imagens.Linhas);
        Assert.Equal((5L, 40, 20, false), (linha.TemplateId, linha.Largura, linha.Altura, linha.Recuperada));
        Assert.Equal((linha.ImagemId, 40, 20, false), (resposta.ImagemId, resposta.Largura, resposta.Altura, resposta.Referenciada));
        var gravado = Assert.Single(_falsos.Arquivos.Gravados);
        Assert.Equal(
            $"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/desenho/imagens/{linha.ImagemId:N}.png", gravado.Key);
        Assert.Equal(gravado.Value.Length, resposta.Bytes);
        // O commit não é cancelável: a desistência no meio deixaria a linha sem o arquivo.
        await _falsos.Unidade.Received(1).SalvarAsync(Arg.Is<CancellationToken>(t => !t.CanBeCanceled));
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Tipo == TiposAuditoria.Alteracao && e.Detalhe == "template 7: imagem enviada"), Ct);
    }

    [Fact]
    public async Task Enviar_JpegComExif_GravaPngOrientadoSemExifEComOLadoLimitado()
    {
        using var bitmap = new SKBitmap(3000, 1000);
        bitmap.Erase(SKColors.White);
        using var dados = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        var jpeg = ComOrientacao(dados.ToArray(), 6);

        var resposta = await Enviar(jpeg);

        // Girada 90°: 1000 × 3000, reduzida ao lado maior de 2480.
        Assert.Equal((827, 2480), (resposta.Largura, resposta.Altura));
        var png = Assert.Single(_falsos.Arquivos.Gravados).Value;
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        Assert.DoesNotContain("Exif", Encoding.Latin1.GetString(png), StringComparison.Ordinal);
        Assert.DoesNotContain("eXIf", Encoding.Latin1.GetString(png), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("GIF89a")]
    [InlineData("RIFF\0\0\0\0WEBPVP8 ")]
    [InlineData("BM\0\0\0\0\0\0")]
    [InlineData("<svg></svg>")]
    public async Task Enviar_OutroTipo_E415SemGravar(string inicio)
    {
        var erro = await Recusado(() => Enviar(Encoding.Latin1.GetBytes(inicio.PadRight(64, 'x'))));

        Assert.Equal((415, "tipo-nao-suportado"), (erro.Status, erro.Codigo));
        Assert.Empty(_falsos.Arquivos.Gravados);
        Assert.Empty(_falsos.Imagens.Linhas);
    }

    [Fact]
    public async Task Enviar_AcimaDe5Mb_E413()
    {
        var grande = new byte[(5 * 1024 * 1024) + 1];
        ApoioDeImagens.Png(2, 2).CopyTo(grande, 0);

        var erro = await Recusado(() => Enviar(grande));

        Assert.Equal((413, "arquivo-grande"), (erro.Status, erro.Codigo));
    }

    [Fact]
    public async Task Enviar_LadoAcimaDe4000OuIlegivel_E400NoArquivo()
    {
        foreach (var conteudo in new[] { ApoioDeImagens.Png(4001, 1), ApoioDeImagens.Png(10, 10)[..20] })
        {
            var erro = await Recusado(() => Enviar(conteudo));

            Assert.Equal((400, "validacao"), (erro.Status, erro.Codigo));
            Assert.Contains("arquivo", erro.Errors!.Keys);
        }

        Assert.Empty(_falsos.Imagens.Linhas);
    }

    [Fact]
    public async Task Enviar_VigesimaPrimeira_E400LimiteImagens()
    {
        for (var i = 0; i < ImagemDeTemplate.Maximo; i++)
        {
            _falsos.Imagens.Linhas.Add(new ImagemDeTemplate(5, Guid.NewGuid(), 1, 1, 1));
        }

        var erro = await Recusado(() => Enviar(ApoioDeImagens.Png(4, 4)));

        Assert.Equal((400, "limite-imagens"), (erro.Status, erro.Codigo));
        Assert.Empty(_falsos.Arquivos.Gravados);
    }

    [Fact]
    public async Task EnviarEApagar_TemplateDeArquivoOuUnidade_SaoRecusados()
    {
        var arquivo = _falsos.Com(new Template(TipoTemplate.Prova, 8, "Arquivo", 20, 4, "1.2"), 6);

        var envio = await Recusado(() => Servico.EnviarAsync(arquivo.PublicId, new MemoryStream(ApoioDeImagens.Png(4, 4)), Ct));
        var exclusao = await Recusado(() => Servico.ApagarAsync(arquivo.PublicId, Guid.NewGuid(), Ct));
        _falsos.Contexto.UnidadeId.Returns(3L);
        var negado = await Recusado(() => Enviar(ApoioDeImagens.Png(4, 4)));

        Assert.Equal(("estado-invalido", "estado-invalido", "acesso-negado"), (envio.Codigo, exclusao.Codigo, negado.Codigo));
        Assert.Empty(await Servico.ListarAsync(arquivo.PublicId, Ct));
    }

    [Fact]
    public async Task ListarEApagar_Referenciada_E409ENaoApaga()
    {
        var usada = await Enviar(ApoioDeImagens.Png(8, 8));
        var livre = await Enviar(ApoioDeImagens.Png(6, 6));
        var desenho = new DesenhoLayout(5);
        desenho.Salvar(
            DesenhosDeTeste.Padrao(new ElementoImagem("img", 1800, 700, 100, 100, usada.ImagemId)), 0);
        _desenhos.ObterAsync(5, Ct).Returns(desenho);

        var lista = await Servico.ListarAsync(_template.PublicId, Ct);
        var erro = await Recusado(() => Servico.ApagarAsync(_template.PublicId, usada.ImagemId, Ct));
        await Servico.ApagarAsync(_template.PublicId, livre.ImagemId, Ct);

        Assert.Equal([(usada.ImagemId, true), (livre.ImagemId, false)], lista.Select(i => (i.ImagemId, i.Referenciada)));
        Assert.Equal((409, "estado-invalido"), (erro.Status, erro.Codigo));
        Assert.Equal(usada.ImagemId, Assert.Single(_falsos.Imagens.Linhas).ImagemId);
        Assert.Single(_falsos.Arquivos.Apagados);
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Detalhe == "template 7: imagem apagada"), Ct);
    }

    [Fact]
    public async Task Apagar_ArquivoQueNaoSai_NaoDeveFalharEAudita()
    {
        var enviada = await Enviar(ApoioDeImagens.Png(8, 8));
        var armazenamento = Substitute.For<IArmazenamentoArquivos>();
        armazenamento.ApagarAsync(default!, default).ThrowsAsyncForAnyArgs(new IOException("disco"));
        var servico = new ImagensService(
            _falsos.Acesso, _falsos.Imagens, _desenhos, armazenamento, new TratadorDeImagem(), _falsos.Unidade,
            new TravasPorTemplate(), NullLogger<ImagensService>.Instance);

        await servico.ApagarAsync(_template.PublicId, enviada.ImagemId, Ct);

        Assert.Empty(_falsos.Imagens.Linhas);
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Detalhe == "template 7: imagem apagada"), Ct);
    }

    [Fact]
    public async Task Apagar_ComOTemplateTravado_DeveEsperarEConferirOQueFoiGravado()
    {
        var enviada = await Enviar(ApoioDeImagens.Png(8, 8));
        using var travas = new TravasPorTemplate();
        var servico = new ImagensService(
            _falsos.Acesso, _falsos.Imagens, _desenhos, _falsos.Arquivos, new TratadorDeImagem(), _falsos.Unidade,
            travas, NullLogger<ImagensService>.Instance);
        Task apagar;
        using (await travas.AguardarAsync(5, Ct))
        {
            apagar = servico.ApagarAsync(_template.PublicId, enviada.ImagemId, Ct);
            Assert.False(apagar.IsCompleted);
            var desenho = new DesenhoLayout(5);
            desenho.Salvar(
                DesenhosDeTeste.Padrao(new ElementoImagem("img", 1800, 700, 100, 100, enviada.ImagemId)), 0);
            _desenhos.ObterAsync(5, Ct).Returns(desenho);
        }

        var erro = await Recusado(() => apagar);

        Assert.Equal("estado-invalido", erro.Codigo);
        Assert.Single(_falsos.Imagens.Linhas);
        Assert.Empty(_falsos.Arquivos.Apagados);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Enviar_ComOCommitFalhandoOuCancelado_DeveApagarOArquivoGravado(bool cancelado)
    {
        Exception falha = cancelado ? new OperationCanceledException() : new InvalidOperationException("banco fora");
        _falsos.Unidade.SalvarAsync(default).ThrowsAsyncForAnyArgs(falha);

        var erro = await Record.ExceptionAsync(() => Enviar(ApoioDeImagens.Png(4, 4)));

        Assert.Same(falha.GetType(), erro!.GetType());
        Assert.Empty(_falsos.Arquivos.Gravados);
        Assert.Single(_falsos.Arquivos.Apagados);
    }

    /// <summary>A vaga que existia antes de tratar a imagem pode sumir: a contagem que vale é a de dentro da trava.</summary>
    [Fact]
    public async Task Enviar_LimiteAtingidoEnquantoTratava_E400SemGravar()
    {
        var tratador = Substitute.For<ITratadorDeImagem>();
        tratador.Normalizar(default!).ReturnsForAnyArgs(_ =>
        {
            for (var i = 0; i < ImagemDeTemplate.Maximo; i++)
            {
                _falsos.Imagens.Linhas.Add(new ImagemDeTemplate(5, Guid.NewGuid(), 1, 1, 1));
            }

            return new ImagemDoDesenho(ApoioDeImagens.Png(4, 4), 4, 4);
        });
        var servico = new ImagensService(
            _falsos.Acesso, _falsos.Imagens, _desenhos, _falsos.Arquivos, tratador, _falsos.Unidade,
            new TravasPorTemplate(), NullLogger<ImagensService>.Instance);

        var erro = await Recusado(
            () => servico.EnviarAsync(_template.PublicId, new MemoryStream(ApoioDeImagens.Png(4, 4)), Ct));

        Assert.Equal("limite-imagens", erro.Codigo);
        Assert.Empty(_falsos.Arquivos.Gravados);
    }

    [Fact]
    public async Task Abrir_DeOutroTemplate_E404()
    {
        var enviada = await Enviar(ApoioDeImagens.Png(8, 8));
        var outro = _falsos.Com(DesenhosDeTeste.Template(), 6);

        var erro = await Recusado(() => Servico.AbrirAsync(outro.PublicId, enviada.ImagemId, Ct));
        await using var propria = await Servico.AbrirAsync(_template.PublicId, enviada.ImagemId, Ct);

        Assert.Equal("nao-encontrado", erro.Codigo);
        Assert.Equal(enviada.Bytes, propria.Tamanho);
    }

    private Task<ImagemDoDesenhoResponse> Enviar(byte[] conteudo)
        => Servico.EnviarAsync(_template.PublicId, new MemoryStream(conteudo), Ct);

    private static async Task<ErroAplicacaoException> Recusado(Func<Task> acao)
        => await Assert.ThrowsAsync<ErroAplicacaoException>(acao);

    /// <summary>Insere, logo depois do início do JPEG, um EXIF só com a orientação.</summary>
    private static byte[] ComOrientacao(byte[] jpeg, byte orientacao)
    {
        byte[] exif =
        [
            0xFF, 0xE1, 0x00, 0x22, (byte)'E', (byte)'x', (byte)'i', (byte)'f', 0, 0,
            (byte)'I', (byte)'I', 0x2A, 0, 8, 0, 0, 0,
            1, 0, 0x12, 0x01, 3, 0, 1, 0, 0, 0, orientacao, 0, 0, 0,
            0, 0, 0, 0,
        ];
        return [.. jpeg[..2], .. exif, .. jpeg[2..]];
    }
}
