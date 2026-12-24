using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;
using Imagens = SistemaCorrecao.Testes.Unidade.Apoio.Imagens;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>"Editar no sistema": o cartão enviado como arquivo vira desenho (US1, FR-013 a FR-016, FR-032).</summary>
public sealed class ImportarDeArquivoTestes
{
    private const string Hash = "hash-do-master";

    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();
    private readonly IDesenhoLayoutRepositorio _desenhos = Substitute.For<IDesenhoLayoutRepositorio>();
    private readonly IDesenhistaDeMaster _desenhista = Substitute.For<IDesenhistaDeMaster>();
    private readonly IMotorDeDesenho _motor = Substitute.For<IMotorDeDesenho>();
    private readonly IRecuperadorDeConteudo _recuperador = Substitute.For<IRecuperadorDeConteudo>();
    private readonly SemaforoDeImportacao _semaforo = new();
    private readonly Template _template;
    private readonly string _pasta;
    private PrazosDaImportacao _prazos = PrazosDaImportacao.Padrao;
    private DesenhoLayout? _gravado;

    public ImportarDeArquivoTestes()
    {
        _template = _falsos.Com(new Template(TipoTemplate.Prova, 7, "Arquivo", 20, 4, "1.2"), 5);
        _template.DefinirMaster("master.png", 2480, 3508, Hash);
        _pasta = $"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/";
        _falsos.Arquivos.Gravados["master.png"] = [1, 2, 3];
        _falsos.Arquivos.Gravados["layout.json"] = "{}"u8.ToArray();
        _desenhista.MedirTextos(default!, default, default).ReturnsForAnyArgs(new Dictionary<string, IReadOnlyList<Area>>());
        _motor.LerGeometria("{}").Returns(Geometria);
        _desenhos.When(d => d.Adicionar(Arg.Any<DesenhoLayout>())).Do(c => _gravado = c.Arg<DesenhoLayout>());
        Publicada(Versao());
        Recupera(Conteudo());
    }

    private static GeometriaGerada Geometria { get; } = GeometriaDoDesenho.Bolhas(
        DesenhosDeTeste.Documento(DesenhosDeTeste.Qr(), DesenhosDeTeste.Grade(), DesenhosDeTeste.Flags()),
        DesenhosDeTeste.Template().PerfilEfetivo());

    private DesenhoService Servico => new(
        _falsos.Acesso, _falsos.Templates, _desenhos, _falsos.Layouts, _falsos.Posicoes, _falsos.Avaliacoes,
        _falsos.Arquivos, _desenhista, _motor, Substitute.For<ILogosDoCliente>(), _falsos.Fila, _falsos.Unidade,
        _falsos.Imagens,
        new ImportacaoDeDesenho(
            _falsos.Acesso, _falsos.Imagens, _falsos.Arquivos, _recuperador, _motor, _semaforo, _prazos, new TravasPorTemplate(),
            NullLogger<ImportacaoDeDesenho>.Instance));

    private VersaoLayout Versao(string? hashDoMaster = Hash, int codigo = 0)
        => VersaoLayout.CargaInicial(
            _template, new ResumoLayout(2480, 3508, 20, 4, 4, codigo, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("layout.json", "ref.png", "h", hashDoMaster), DateTime.UtcNow, 1);

    private void Publicada(VersaoLayout layout) => _falsos.Layouts.PublicadaAsync(5, default).ReturnsForAnyArgs(layout);

    private void Recupera(ConteudoRecuperado conteudo)
        => _recuperador.RecuperarAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(conteudo);

    private static ConteudoRecuperado Conteudo(params (Guid Id, int Lado)[] recortes)
    {
        if (recortes.Length == 0)
        {
            recortes = [(Guid.NewGuid(), 100)];
        }

        List<ElementoDoDesenho> elementos = [new ElementoTexto("rec-t1", 700, 700, 800, 100, "Recuperado", 10)];
        elementos.AddRange(recortes.Select((r, i) => new ElementoImagem($"rec-i{i + 1}", 1800, 700, r.Lado, r.Lado, r.Id)));
        return new ConteudoRecuperado(
            elementos,
            [.. recortes.Select(r => new RecorteRecuperado(r.Id, new ImagemDoDesenho(Imagens.Png(r.Lado, r.Lado), r.Lado, r.Lado)))],
            new ContagemRecuperada(1, recortes.Length, 0, 0, 2),
            [AvisoDeImportacao.OcrIncompleto]);
    }

    private Task<DesenhoResponse> Importar(int revisao = 0, int? versao = null, bool? recuperar = null)
        => Servico.ImportarDeArquivoAsync(_template.PublicId, new(revisao, versao, recuperar), Ct);

    private static List<string> Ids(DesenhoResponse resposta)
        => [.. resposta.Documento.GetProperty("elementos").EnumerateArray().Select(e => e.GetProperty("id").GetString()!)];

    private static IEnumerable<string> Codigos(DesenhoResponse resposta) => resposta.Avisos.Select(a => a.Codigo);

    private static Task<ErroAplicacaoException> Lancado(Func<Task> acao)
        => Assert.ThrowsAsync<ErroAplicacaoException>(acao);

    [Fact]
    public async Task ImportarDeArquivo_ComRecuperacao_DeveTrocarAOrigemGravarTudoUmaVezEAuditar()
    {
        var resposta = await Importar();

        Assert.Equal(OrigemDoMaster.Desenho, _template.OrigemMaster);
        Assert.Equal((1, true), (resposta.Revisao, resposta.Importado));
        Assert.Null(resposta.ImportadoDe);
        Assert.Equal(new RecuperadosResponse(1, 1, 0, 0, 2), resposta.Recuperados);
        Assert.Equal(["ocr-incompleto"], Codigos(resposta));
        var ids = Ids(resposta);
        Assert.Contains("rec-t1", ids);
        Assert.Contains("rec-i1", ids);
        Assert.DoesNotContain("linha", ids);
        var linha = Assert.Single(_falsos.Imagens.Linhas);
        Assert.True(linha.Recuperada);
        Assert.Contains($"{_pasta}desenho/imagens/{linha.ImagemId:N}.png", _falsos.Arquivos.Gravados.Keys);
        await _falsos.Unidade.Received(1).SalvarAsync(Arg.Any<CancellationToken>());
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Detalhe == "template 7: cartão de arquivo levado ao editor, layout 1"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportarDeArquivo_SemRecuperar_DeveTrazerSoAGeometriaComMolduraELinha()
    {
        var resposta = await Importar(recuperar: false);

        Assert.Null(resposta.Recuperados);
        Assert.Empty(resposta.Avisos);
        // A moldura não cabe: cruzaria o QR desta geometria.
        Assert.Contains("linha", Ids(resposta));
        await _recuperador.DidNotReceiveWithAnyArgs().RecuperarAsync(default!, default!, default!, default, default);
    }

    /// <summary>Hash nulo (carga inicial) ou diferente, e as bolhas do layout não estão no master.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("outro-hash")]
    public async Task ImportarDeArquivo_MasterIncompativel_DeveAvisarSemRecuperar(string? hashDaVersao)
    {
        Publicada(Versao(hashDaVersao));

        var resposta = await Importar();

        Assert.Equal(["master-diferente"], Codigos(resposta));
        Assert.Contains("Extraia e publique", resposta.Avisos[0].Mensagem);
        Assert.Contains("linha", Ids(resposta));
        await _recuperador.DidNotReceiveWithAnyArgs().RecuperarAsync(default!, default!, default!, default, default);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("outro-hash")]
    public async Task ImportarDeArquivo_MasterConferidoPelasBolhas_DeveRecuperarEAvisar(string? hashDaVersao)
    {
        Publicada(Versao(hashDaVersao));
        _motor.DetectarBolhas(Arg.Any<byte[]>()).Returns([.. Geometria.Circulos()]);

        var resposta = await Importar();

        Assert.Equal(["master-conferido", "ocr-incompleto"], Codigos(resposta));
        Assert.Equal(new RecuperadosResponse(1, 1, 0, 0, 2), resposta.Recuperados);
        Assert.Contains("rec-t1", Ids(resposta));
    }

    [Fact]
    public async Task ImportarDeArquivo_HashIgual_NaoDeveDetectarBolhas()
    {
        var resposta = await Importar();

        Assert.DoesNotContain("master-conferido", Codigos(resposta));
        _motor.DidNotReceiveWithAnyArgs().DetectarBolhas(default!);
    }

    [Fact]
    public async Task ImportarDeArquivo_DeteccaoQueFalha_DeveAvisarMasterDiferente()
    {
        Publicada(Versao(null));
        _motor.DetectarBolhas(Arg.Any<byte[]>()).Throws(new InvalidDataException("ilegível"));

        var resposta = await Importar();

        Assert.Equal(["master-diferente"], Codigos(resposta));
    }

    [Fact]
    public async Task ImportarDeArquivo_DeteccaoAlemDoPrazoTotal_DeveInterromperSemGravar()
    {
        Publicada(Versao(null));
        _prazos = _prazos with { Total = TimeSpan.FromMilliseconds(100) };
        using var liberar = new ManualResetEventSlim();
        _motor.DetectarBolhas(Arg.Any<byte[]>()).Returns(_ =>
        {
            liberar.Wait(TimeSpan.FromSeconds(30));
            return [];
        });

        var erro = await Lancado(() => Importar());
        liberar.Set();

        Assert.Equal((503, "importacao-expirou"), (erro.Status, erro.Codigo));
        await _falsos.Unidade.DidNotReceiveWithAnyArgs().SalvarAsync(default);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportarDeArquivo_RecuperacaoQueFalhaOuDemora_DeveTrazerSoAGeometria(bool demora)
    {
        if (demora)
        {
            _prazos = _prazos with { Recuperacao = TimeSpan.FromMilliseconds(100) };
            _recuperador.RecuperarAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(async c =>
            {
                await Task.Delay(TimeSpan.FromSeconds(30), c.Arg<CancellationToken>());
                return Conteudo();
            });
        }
        else
        {
            _recuperador.RecuperarAsync(default!, default!, default!, default, default)
                .ThrowsAsyncForAnyArgs(new InvalidOperationException("falhou"));
        }

        var resposta = await Importar();

        Assert.Equal(["recuperacao-falhou"], Codigos(resposta));
        Assert.Null(resposta.Recuperados);
        Assert.Contains("linha", Ids(resposta));
    }

    [Fact]
    public async Task ImportarDeArquivo_PassadoOPrazoTotal_DeveInterromperSemGravar()
    {
        _prazos = _prazos with { Total = TimeSpan.FromMilliseconds(100) };
        _recuperador.RecuperarAsync(default!, default!, default!, default, default).ReturnsForAnyArgs(async c =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), c.Arg<CancellationToken>());
            return Conteudo();
        });

        var erro = await Lancado(() => Importar());

        Assert.Equal((503, "importacao-expirou"), (erro.Status, erro.Codigo));
        await _falsos.Unidade.DidNotReceiveWithAnyArgs().SalvarAsync(default);
        Assert.Empty(_falsos.Imagens.Linhas);
    }

    [Fact]
    public async Task ImportarDeArquivo_ComOutraEmAndamento_DeveResponder503ELiberarDepois()
    {
        using (_semaforo.Reservar())
        {
            var erro = await Lancado(() => Importar());
            Assert.Equal((503, "importacao-em-andamento"), (erro.Status, erro.Codigo));
            // Sem recuperação não há disputa.
            Assert.Equal(1, (await Importar(recuperar: false)).Revisao);
        }

        Assert.Equal(OrigemDoMaster.Desenho, _template.OrigemMaster);
        using var livre = _semaforo.Reservar();
    }

    [Fact]
    public async Task ImportarDeArquivo_RecortesDoDesenhoSubstituido_DevemSairSoDepoisDeSalvar()
    {
        var (antigo, daPessoa) = Antigo();
        var apagadosNoSalvar = -1;
        _falsos.Unidade.SalvarAsync(default).ReturnsForAnyArgs(_ =>
        {
            apagadosNoSalvar = _falsos.Arquivos.Apagados.Count;
            return Task.CompletedTask;
        });

        await Importar(revisao: 1);

        Assert.Equal(0, apagadosNoSalvar);
        Assert.Equal([$"{_pasta}desenho/imagens/{antigo:N}.png"], _falsos.Arquivos.Apagados);
        Assert.DoesNotContain(_falsos.Imagens.Linhas, l => l.ImagemId == antigo);
        Assert.Contains(_falsos.Imagens.Linhas, l => l.ImagemId == daPessoa);
    }

    [Fact]
    public async Task ImportarDeArquivo_FalhaAoSalvar_NaoDeveApagarOsRecortesAntigos()
    {
        var (antigo, _) = Antigo();
        var novo = Guid.NewGuid();
        Recupera(Conteudo((novo, 100)));
        _falsos.Unidade.SalvarAsync(default).ThrowsAsyncForAnyArgs(new InvalidOperationException("banco fora"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Importar(revisao: 1));

        Assert.Contains($"{_pasta}desenho/imagens/{antigo:N}.png", _falsos.Arquivos.Gravados.Keys);
        // Só o arquivo que a própria importação gravou é desfeito.
        Assert.Equal([$"{_pasta}desenho/imagens/{novo:N}.png"], _falsos.Arquivos.Apagados);
    }

    /// <summary>
    /// Duplo envio: a primeira restauração confirmou a imagem; a segunda grava o mesmo id (ela ainda não via a linha),
    /// perde no índice único e não pode apagar o arquivo da primeira.
    /// </summary>
    [Fact]
    public async Task ImportarDeArquivo_SegundaGravacaoDoMesmoId_NaoDeveApagarAImagemConfirmada()
    {
        var imagem = Guid.NewGuid();
        Desenhada(imagem, PerfilDeVersao.PerfilEfetivo("1.2", 4, 0));
        var chave = $"{_pasta}desenho/imagens/{imagem:N}.png";
        _falsos.Arquivos.Gravados[chave] = Imagens.Png(8, 8);
        _falsos.Unidade.SalvarAsync(default).ThrowsAsyncForAnyArgs(Erro.Duplicado("imagemId"));

        var erro = await Lancado(() => Importar(versao: 2));

        Assert.Equal((409, "conflito"), (erro.Status, erro.Codigo));
        Assert.Empty(_falsos.Arquivos.Apagados);
        Assert.Contains(chave, _falsos.Arquivos.Gravados.Keys);
    }

    /// <summary>A foto desenhada não reconhece texto: não disputa a vez do OCR.</summary>
    [Fact]
    public async Task ImportarDeArquivo_VersaoDesenhadaComOcrOcupado_DeveRestaurar()
    {
        Desenhada(Guid.NewGuid(), PerfilDeVersao.PerfilEfetivo("1.2", 4, 0));
        using var vez = _semaforo.Reservar();

        Assert.Equal(1, (await Importar(versao: 2)).Revisao);
    }

    /// <summary>A versão 2 do template, desenhada com uma imagem, com a foto no armazenamento.</summary>
    private DocumentoDesenho Desenhada(Guid imagem, PerfilDeVersao perfil)
    {
        var desenhada = VersaoLayout.Desenho(5, 2, "Motivo", new Area(100, 100, 540, 540), 1, importado: false);
        desenhada.ConcluirExtracao(
            new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("layout.json", "ref.png", "h", "outro"), _template);
        _falsos.Layouts.ObterAsync(5, 2, default).ReturnsForAnyArgs(desenhada);
        var documento = DesenhosDeTeste.Padrao(new ElementoImagem("img", 1800, 700, 100, 100, imagem));
        _falsos.Arquivos.Gravados[$"{_pasta}layouts/v2/desenho.json"] =
            Encoding.UTF8.GetBytes(EsquemaDoDesenho.Serializar(documento));
        _falsos.Arquivos.Gravados[$"{_pasta}layouts/v2/perfil.json"] = JsonSerializer.SerializeToUtf8Bytes(perfil);
        _falsos.Arquivos.Gravados[$"{_pasta}layouts/v2/img-{imagem:N}.png"] = Imagens.Png(8, 8);
        return documento;
    }

    /// <summary>Um desenho anterior com um recorte recuperado e uma imagem enviada pela pessoa.</summary>
    private (Guid Recorte, Guid DaPessoa) Antigo()
    {
        var (recorte, daPessoa) = (Guid.NewGuid(), Guid.NewGuid());
        var desenho = new DesenhoLayout(5);
        desenho.Salvar(
            DesenhosDeTeste.Padrao(
                new ElementoImagem("a", 1800, 700, 100, 100, recorte), new ElementoImagem("b", 1950, 700, 100, 100, daPessoa)),
            0);
        _desenhos.ObterAsync(5, default).ReturnsForAnyArgs(desenho);
        foreach (var (id, recuperada) in new[] { (recorte, true), (daPessoa, false) })
        {
            _falsos.Imagens.Linhas.Add(new ImagemDeTemplate(5, id, 10, 10, 100, recuperada));
            _falsos.Arquivos.Gravados[$"{_pasta}desenho/imagens/{id:N}.png"] = Imagens.Png(10, 10);
        }

        return (recorte, daPessoa);
    }

    [Fact]
    public async Task ImportarDeArquivo_AcimaDoLimiteDeImagens_DeveFicarComAsMaiores()
    {
        for (var i = 0; i < ImagemDeTemplate.Maximo - 1; i++)
        {
            _falsos.Imagens.Linhas.Add(new ImagemDeTemplate(5, Guid.NewGuid(), 10, 10, 100));
        }

        var (pequeno, grande) = (Guid.NewGuid(), Guid.NewGuid());
        Recupera(Conteudo((pequeno, 50), (grande, 200)));

        var resposta = await Importar();

        Assert.Equal(ImagemDeTemplate.Maximo, _falsos.Imagens.Linhas.Count);
        Assert.Contains(_falsos.Imagens.Linhas, l => l.ImagemId == grande);
        Assert.DoesNotContain(_falsos.Arquivos.Gravados.Keys, k => k.Contains($"{pequeno:N}", StringComparison.Ordinal));
        Assert.Contains("limite-imagens", Codigos(resposta));
        Assert.Equal(new RecuperadosResponse(1, 1, 0, 0, 3), resposta.Recuperados);
        Assert.Single(Ids(resposta), id => id.StartsWith("rec-i", StringComparison.Ordinal));
        await _recuperador.Received(1).RecuperarAsync(
            Arg.Any<byte[]>(), Arg.Any<DocumentoDesenho>(), Arg.Any<GeometriaGerada>(), 1, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportarDeArquivo_VersaoDesenhada_DeveRestaurarAFotoEAvisarOPerfil()
    {
        var imagem = Guid.NewGuid();
        var documento = Desenhada(imagem, PerfilDeVersao.PerfilEfetivo("1.2", 2, 0));

        var resposta = await Importar(versao: 2);

        Assert.Equal((1, false), (resposta.Revisao, resposta.Importado));
        Assert.Null(resposta.Recuperados);
        Assert.Equal(["perfil-alterado"], Codigos(resposta));
        Assert.Equal(documento.Elementos.Select(e => e.Id), Ids(resposta));
        Assert.Contains($"{_pasta}desenho/imagens/{imagem:N}.png", _falsos.Arquivos.Gravados.Keys);
        Assert.Equal(imagem, Assert.Single(_falsos.Imagens.Linhas).ImagemId);
    }

    [Theory]
    [InlineData("origem", "estado-invalido")]
    [InlineData("uso", "estado-invalido")]
    [InlineData("sem-master", "estado-invalido")]
    [InlineData("revisao", "conflito")]
    [InlineData("versao", "nao-encontrado")]
    [InlineData("sem-layout", "estado-invalido")]
    [InlineData("codigo", "codigo-deficiencia-invalido")]
    public async Task ImportarDeArquivo_Recusas_NaoDevemGravar(string caso, string codigo)
    {
        int? versao = null;
        var revisao = 0;
        var template = _template;
        switch (caso)
        {
            case "origem":
                _template.ConfigurarCartao(OrigemDoMaster.Desenho, null, null, emUso: false);
                break;
            case "uso":
                _falsos.Avaliacoes.TemplateEmUsoAsync(5, default).ReturnsForAnyArgs(true);
                break;
            case "sem-master":
                template = _falsos.Com(new Template(TipoTemplate.Prova, 8, "Vazio", 20, 4, "1.2"), 6);
                break;
            case "revisao":
                revisao = 3;
                break;
            case "versao":
                versao = 9;
                break;
            case "sem-layout":
                _falsos.Layouts.PublicadaAsync(5, default).ReturnsForAnyArgs((VersaoLayout?)null);
                break;
            case "codigo":
                Publicada(Versao(codigo: 7));
                break;
        }

        var erro = await Lancado(() => Servico.ImportarDeArquivoAsync(template.PublicId, new(revisao, versao), Ct));

        Assert.Equal(codigo, erro.Codigo);
        await _falsos.Unidade.DidNotReceiveWithAnyArgs().SalvarAsync(default);
        using var livre = _semaforo.Reservar();
    }

    [Fact]
    public void Escolher_DevePreferirAPublicadaDepoisADoMasterAtualEDepoisAMaisRecente()
    {
        var publicada = Versao();
        var rascunhos = new[] { (2, Hash), (3, "velho") }.Select(v =>
        {
            var layout = VersaoLayout.Extracao(5, v.Item1, "Motivo", new Area(100, 100, 540, 540));
            layout.ConcluirExtracao(
                new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
                new ArquivosDoLayout("layout.json", "ref.png", "h", v.Item2), _template);
            return layout;
        }).ToList();

        Assert.Same(publicada, MasterDaVersaoHelper.Escolher(publicada, rascunhos, "velho"));
        Assert.Equal(2, MasterDaVersaoHelper.Escolher(null, rascunhos, Hash)!.Versao);
        Assert.Equal(3, MasterDaVersaoHelper.Escolher(null, rascunhos, "nenhum")!.Versao);
        Assert.Null(MasterDaVersaoHelper.Escolher(null, [], Hash));
    }
}
