using System.Text;
using NSubstitute;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Publicação da versão desenhada (data-model) e recusa das operações de arquivo (US1.8).</summary>
public sealed class PublicacaoDoDesenhoTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();
    private readonly Template _template;
    private readonly VersaoLayout _layout;
    private readonly IMotorDeLayout _motor = Substitute.For<IMotorDeLayout>();

    public PublicacaoDoDesenhoTestes()
    {
        _template = _falsos.Com(DesenhosDeTeste.Template(), 5);
        _layout = VersaoLayout.Desenho(5, 2, "Motivo", new Area(100, 100, 540, 540), 1, importado: false);
        _layout.ConcluirExtracao(
            new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("l.json", "ref.png", "h", "hash-do-master"), _template);
        _falsos.Layouts.ObterAsync(5, 2, Ct).Returns(_layout);
        _falsos.Arquivos.Gravados[$"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/layouts/v2/desenho.json"] =
            Encoding.UTF8.GetBytes(EsquemaDoDesenho.Serializar(DesenhosDeTeste.Padrao()));
        _falsos.Arquivos.Gravados["l.json"] = "{}"u8.ToArray();
        _motor.Bolhas("{}").Returns([]);
        _falsos.Posicoes.ListarAsync(5, Ct).Returns([]);
        _falsos.Layouts.ListarAsync(5, Ct).Returns([_layout]);
        _falsos.Unidade.EmTransacaoAsync(default(Func<Task<bool>>)!, default)
            .ReturnsForAnyArgs(c => c.Arg<Func<Task<bool>>>()());
    }

    private LayoutService Layouts => new(
        _falsos.Acesso, _falsos.Layouts, _falsos.Posicoes, _falsos.Avaliacoes, _falsos.Arquivos,
        _motor, _falsos.Fila, _falsos.Unidade, TimeProvider.System);

    [Fact]
    public async Task Publicar_promove_o_master_e_as_posicoes_da_versao()
    {
        List<PosicaoTemplate> gravadas = [];
        _falsos.Posicoes.When(p => p.Adicionar(Arg.Any<PosicaoTemplate>())).Do(c => gravadas.Add(c.Arg<PosicaoTemplate>()));

        var publicada = await Layouts.PublicarAsync(_template.PublicId, 2, Ct);

        Assert.Equal("Publicada", publicada.Situacao);
        Assert.Equal(
            $"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/layouts/v2/master.png", _template.ArquivoMaster);
        Assert.Equal("hash-do-master", _template.MasterHash);
        Assert.Equal(5, gravadas.Count);
        Assert.NotNull(_template.PrimeiraPublicacaoEm);
    }

    [Fact]
    public async Task Publicar_com_alinhamento_fraco_e_recusado_sem_tocar_no_template()
    {
        var fraca = ComAvisos(new AvisoDeLayout(CodigosDeAviso.AlinhamentoFraco, "Pouca estrutura."));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Layouts.PublicarAsync(_template.PublicId, 3, Ct));

        Assert.Equal("alinhamento-fraco", erro.Codigo);
        Assert.False(_template.TemMaster);
        Assert.Equal(SituacaoLayout.Rascunho, fraca.Situacao);
        _falsos.Posicoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Publicar_com_conferencia_reprovada_e_recusado_com_as_mensagens()
    {
        var reprovada = ComAvisos(
            new AvisoDeLayout("bolha-nao-detectada", "A bolha A da questão 1 não foi detectada.", Bloqueante: true),
            new AvisoDeLayout("centro-deslocado", "O centro da bolha B saiu do lugar.", Bloqueante: true),
            new AvisoDeLayout("sobreposicao", "Aviso que não bloqueia."));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Layouts.PublicarAsync(_template.PublicId, 3, Ct));

        Assert.Equal("conferencia-reprovada", erro.Codigo);
        Assert.Equal(
            ["A bolha A da questão 1 não foi detectada.", "O centro da bolha B saiu do lugar."], erro.Errors!["avisos"]);
        Assert.False(_template.TemMaster);
        Assert.Equal(SituacaoLayout.Rascunho, reprovada.Situacao);
        _falsos.Posicoes.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Alinhamento_fraco_tem_prioridade_e_a_resposta_diz_o_que_bloqueia()
    {
        ComAvisos(
            new AvisoDeLayout("bolha-nao-detectada", "Bolha não detectada.", Bloqueante: true),
            new AvisoDeLayout(CodigosDeAviso.AlinhamentoFraco, "Pouca estrutura."),
            new AvisoDeLayout("sobreposicao", "Aviso que não bloqueia."));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Layouts.PublicarAsync(_template.PublicId, 3, Ct));
        var resumo = Assert.Single(await Layouts.ListarAsync(_template.PublicId, Ct), l => l.Versao == 3);

        Assert.Equal("alinhamento-fraco", erro.Codigo);
        Assert.Equal(["bolha-nao-detectada", "alinhamento-fraco"], resumo.Bloqueios);
    }

    private VersaoLayout ComAvisos(params AvisoDeLayout[] avisos)
    {
        var versao = VersaoLayout.Desenho(5, 3, "Motivo", new Area(100, 100, 540, 540), 1, importado: false);
        versao.ConcluirExtracao(
            new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("l.json", "ref.png", "h", "hash-do-master"), _template, avisos);
        _falsos.Layouts.ObterAsync(5, 3, Ct).Returns(versao);
        _falsos.Layouts.ListarAsync(5, Ct).Returns([versao]);
        return versao;
    }

    [Theory]
    [InlineData(true, OrigemDoMaster.Desenho)]
    [InlineData(false, OrigemDoMaster.Arquivo)]
    public async Task Publicar_e_recusado_com_uso_ou_origem_de_arquivo(bool emUso, OrigemDoMaster origem)
    {
        _template.ConfigurarCartao(origem, null, null, emUso: false);
        _falsos.Avaliacoes.TemplateEmUsoAsync(5, Ct).Returns(emUso);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Layouts.PublicarAsync(_template.PublicId, 2, Ct));

        Assert.Equal("estado-invalido", erro.Codigo);
        Assert.False(_template.TemMaster);
        Assert.Equal(SituacaoLayout.Rascunho, _layout.Situacao);
    }

    [Fact]
    public async Task Publicacao_e_auditada_antes_de_apagar_as_previas()
    {
        var antiga = Extraida("hash-antigo");
        _falsos.Layouts.ListarAsync(5, Ct).Returns([_layout, antiga]);
        var apagadasNaAuditoria = -1;
        _falsos.Auditoria.When(a => a.RegistrarAsync(Arg.Any<EventoAuditoria>(), Ct))
            .Do(_ => apagadasNaAuditoria = _falsos.Arquivos.Apagados.Count);

        await Layouts.PublicarAsync(_template.PublicId, 2, Ct);

        Assert.Equal(0, apagadasNaAuditoria);
        Assert.Single(_falsos.Arquivos.Apagados);
    }

    /// <summary>"hash-do-master" é o da versão desenhada: o master do template com ele foi promovido dela.</summary>
    [Theory]
    [InlineData("hash-enviado", "hash-enviado", 3508, "master.png")]
    [InlineData("hash-enviado", "hash-antigo", 3508, "master.png")]
    [InlineData("hash-enviado", null, 3508, "master.png")]
    [InlineData("hash-enviado", "hash-enviado", 3000, "ref.png")]
    [InlineData("hash-do-master", "hash-antigo", 3508, "ref.png")]
    [InlineData("hash-do-master", null, 3508, "ref.png")]
    [InlineData("hash-do-master", "hash-do-master", 3508, "master.png")]
    public async Task Previa_so_cai_na_referencia_quando_o_master_nao_serve_ao_layout(
        string hashDoTemplate, string? hashDoLayout, int alturaDoMaster, string esperada)
    {
        _template.DefinirMaster("master.png", 2480, alturaDoMaster, hashDoTemplate);
        _falsos.Arquivos.Gravados["master.png"] = "master.png"u8.ToArray();
        _falsos.Arquivos.Gravados["ref.png"] = "ref.png"u8.ToArray();
        _falsos.Layouts.ObterAsync(5, 1, Ct).Returns(Extraida(hashDoLayout));
        _motor.Previa(default!, default!).ReturnsForAnyArgs([9]);

        await using var previa = await Layouts.PreviaAsync(_template.PublicId, 1, Ct);

        _motor.Received(1).Previa(Arg.Is<byte[]>(b => Encoding.UTF8.GetString(b) == esperada), "{}");
    }

    private VersaoLayout Extraida(string? hashDoMaster) => VersaoLayout.CargaInicial(
        _template, new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
        new ArquivosDoLayout("l.json", "ref.png", "h", hashDoMaster), DateTime.UtcNow, 1);

    [Fact]
    public async Task Cartao_desenhado_nao_recebe_extracao_nem_posicoes()
    {
        var posicoes = new PosicaoService(
            _falsos.Acesso, _falsos.Layouts, _falsos.Posicoes, _falsos.Arquivos, Substitute.For<IMotorDeLayout>(),
            _falsos.Unidade);

        foreach (var acao in new Func<Task>[]
        {
            () => Layouts.ExtrairAsync(_template.PublicId, new ExtrairLayoutRequest("Motivo", null), Ct),
            () => posicoes.SalvarAsync(_template.PublicId, new SalvarPosicoesRequest([]), Ct),
        })
        {
            var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(acao);
            Assert.Equal("O cartão deste template é desenhado no sistema.", erro.Titulo);
        }

        _falsos.Layouts.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }
}
