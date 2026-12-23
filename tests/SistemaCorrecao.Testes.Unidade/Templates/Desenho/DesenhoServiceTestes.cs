using System.Text;
using System.Text.Json;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using OmrEngine.Layouts;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;
using Imagens = SistemaCorrecao.Testes.Unidade.Apoio.Imagens;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class DesenhoServiceTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();
    private readonly IDesenhoLayoutRepositorio _desenhos = Substitute.For<IDesenhoLayoutRepositorio>();
    private readonly IDesenhistaDeMaster _desenhista = Substitute.For<IDesenhistaDeMaster>();
    private readonly IMotorDeDesenho _motor = Substitute.For<IMotorDeDesenho>();
    private readonly ILogosDoCliente _logos = Substitute.For<ILogosDoCliente>();
    private readonly Template _template;

    public DesenhoServiceTestes()
    {
        _template = _falsos.Com(DesenhosDeTeste.Template(), 5);
        _desenhista.MedirTextos(default!, default, default).ReturnsForAnyArgs(new Dictionary<string, IReadOnlyList<Area>>());
    }

    private DesenhoService Servico => new(
        _falsos.Acesso, _falsos.Templates, _desenhos, _falsos.Layouts, _falsos.Posicoes, _falsos.Avaliacoes,
        _falsos.Arquivos, _desenhista, _motor, _logos, _falsos.Fila, _falsos.Unidade);

    [Fact]
    public async Task Sem_desenho_devolve_a_pagina_em_branco_com_perfil_e_o_que_falta()
    {
        _logos.ObterAsync(DonoDoLogo.Empresa, Ct).Returns(new ImagemDeLogo([1], "image/png"));

        var resposta = await Servico.ObterAsync(_template.PublicId, Ct);

        Assert.Equal((0, false), (resposta.Revisao, resposta.Importado));
        Assert.Null(resposta.AtualizadoEm);
        Assert.Null(resposta.ImportadoDe);
        Assert.Empty(resposta.Documento.GetProperty("elementos").EnumerateArray());
        Assert.Equal(["ausente", "deficiente", "abandono", "transferido"], resposta.Perfil.Flags);
        Assert.Equal((string.Empty, 5), (resposta.Perfil.LetrasCodigo, resposta.Perfil.PorLinha));
        Assert.Equal((false, true), (resposta.Logos.Cliente, resposta.Logos.Empresa));
        Assert.Contains(resposta.Problemas, p => p.Codigo == "componente-obrigatorio");
    }

    [Fact]
    public async Task Salva_o_desenho_com_problemas_audita_e_os_devolve()
    {
        var documento = DesenhosDeTeste.Documento(
            DesenhosDeTeste.Qr(), new ElementoLogo("logo", 1800, 700, 300, 300, DonoDoLogo.Cliente));
        _motor.VerificarAgrupamento(default!, default)
            .ReturnsForAnyArgs(new ProblemaDeDesenho("agrupamento", "Colunas próximas."));
        DesenhoLayout? gravado = null;
        _desenhos.When(d => d.Adicionar(Arg.Any<DesenhoLayout>())).Do(c => gravado = c.Arg<DesenhoLayout>());

        var resposta = await Servico.SalvarAsync(_template.PublicId, Pedido(0, documento), Ct);

        Assert.Equal(1, resposta.Revisao);
        Assert.NotNull(gravado);
        Assert.Equal(5, gravado.TemplateId);
        await _falsos.Unidade.Received(1).SalvarAsync(Ct);
        Assert.Contains(resposta.Problemas, p => p.Codigo == "agrupamento");
        Assert.Equal("logo", resposta.Problemas.Single(p => p.Codigo == "logo-indisponivel").ElementoId);
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Tipo == TiposAuditoria.Alteracao && e.Detalhe == "template 7: desenho salvo"), Ct);
    }

    [Fact]
    public async Task Revisao_antiga_e_conflito_sem_gravar()
    {
        Existente(DesenhosDeTeste.Padrao());

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.SalvarAsync(_template.PublicId, Pedido(0, DesenhosDeTeste.Padrao()), Ct));

        Assert.Equal("conflito", erro.Codigo);
        await _falsos.Unidade.DidNotReceiveWithAnyArgs().SalvarAsync(default);
    }

    [Fact]
    public async Task Origem_Arquivo_recusa_salvar_renderizar_e_importar_mas_nao_obter()
    {
        var arquivo = _falsos.Com(new Template(TipoTemplate.Prova, 8, "Arquivo", 20, 4, "1.2"), 6);

        await Recusado(() => Servico.SalvarAsync(arquivo.PublicId, Pedido(0, DesenhosDeTeste.Padrao()), Ct));
        await Recusado(() => Servico.RenderizarAsync(arquivo.PublicId, new RenderizarDesenhoRequest(0, "Motivo"), Ct));
        await Recusado(() => Servico.ImportarAsync(arquivo.PublicId, _template.PublicId, new(0), Ct));
        Assert.Equal(0, (await Servico.ObterAsync(arquivo.PublicId, Ct)).Revisao);
    }

    [Theory]
    [InlineData(TipoTemplate.Qse, "1.2")]
    [InlineData(TipoTemplate.Discursivo, "discursivo-1.0")]
    [InlineData(TipoTemplate.Prova, "discursivo-1.0")]
    public async Task So_template_de_prova_com_perfil_tem_desenho(TipoTemplate tipo, string versao)
    {
        var outro = _falsos.Com(new Template(tipo, 8, "Outro", 20, 4, versao), 6);

        await Recusado(() => Servico.ObterAsync(outro.PublicId, Ct));
        await Recusado(() => Servico.PreviaAsync(outro.PublicId, Ct));
    }

    [Fact]
    public async Task Usuario_restrito_a_unidade_nao_grava_e_template_alheio_nao_existe()
    {
        _falsos.Contexto.UnidadeId.Returns(3L);

        var negado = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.SalvarAsync(_template.PublicId, Pedido(0, DesenhosDeTeste.Padrao()), Ct));
        var ausente = await Assert.ThrowsAsync<ErroAplicacaoException>(() => Servico.ObterAsync(Guid.NewGuid(), Ct));

        Assert.Equal(("acesso-negado", "nao-encontrado"), (negado.Codigo, ausente.Codigo));
    }

    [Fact]
    public async Task Previa_desenha_o_rascunho_com_1240_de_largura()
    {
        var documento = DesenhosDeTeste.Padrao();
        Existente(documento);
        _desenhista.Desenhar(default!, default!, default!, default, default).ReturnsForAnyArgs(new MasterDesenhado([1, 2], 1240, 1754, []));

        await using var previa = await Servico.PreviaAsync(_template.PublicId, Ct);

        Assert.Equal(("image/png", 2L), (previa.TipoConteudo, previa.Tamanho));
        _desenhista.Received(1).Desenhar(
            Arg.Any<DocumentoDesenho>(), Arg.Any<PerfilDeVersao>(), Arg.Any<LogosDoDesenho>(), 1240,
            Arg.Any<ImagensDoDesenho>());
    }

    [Fact]
    public async Task Renderizar_cria_a_versao_fotografa_o_desenho_e_os_logos_e_enfileira()
    {
        var documento = DesenhosDeTeste.Padrao(new ElementoLogo("logo", 1800, 700, 300, 300, DonoDoLogo.Cliente));
        Existente(documento);
        _logos.ObterAsync(DonoDoLogo.Cliente, Ct).Returns(new ImagemDeLogo([7], "image/jpeg"));
        _falsos.Layouts.UltimaVersaoAsync(5, Ct).Returns(2);
        var job = Guid.NewGuid();
        _falsos.Fila.EnfileirarAsync(Arg.Any<NovoJob<RenderizarDesenhoParametros>>(), Ct).Returns(job);
        VersaoLayout? versao = null;
        _falsos.Layouts.When(l => l.Adicionar(Arg.Any<VersaoLayout>())).Do(c => versao = c.Arg<VersaoLayout>());

        var aceita = await Servico.RenderizarAsync(_template.PublicId, new(1, "Cartão do bimestre"), Ct);

        Assert.Equal((job, 3), (aceita.JobId, aceita.Versao));
        Assert.Equal(
            (OrigemLayout.Desenho, SituacaoLayout.Extraindo, (int?)1, "Cartão do bimestre"),
            (versao!.Origem, versao.Situacao, versao.DesenhoRevisao, versao.Motivo));
        var pasta = $"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/layouts/v3/";
        Assert.Equal(
            [pasta + "desenho.json", pasta + "perfil.json", pasta + "logo-cliente.jpg"], _falsos.Arquivos.Gravados.Keys);
        Assert.Equal(
            EsquemaDoDesenho.Serializar(documento),
            Encoding.UTF8.GetString(_falsos.Arquivos.Gravados[pasta + "desenho.json"]));
        await _falsos.Fila.Received(1).EnfileirarAsync(
            Arg.Is<NovoJob<RenderizarDesenhoParametros>>(n => n.Tipo == TipoJob.RenderizarDesenho
                && n.ReferenciaTipo == "Template" && n.ReferenciaId == _template.PublicId
                && n.Parametros.LayoutId == versao.PublicId),
            Ct);
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Detalhe == "template 7: desenho renderizado, layout 3"), Ct);
    }

    [Fact]
    public async Task Renderizar_recusa_uso_revisao_geracao_em_andamento_e_problemas()
    {
        Existente(DesenhosDeTeste.Padrao());
        var pedido = new RenderizarDesenhoRequest(1, "Motivo");

        var revisao = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.RenderizarAsync(_template.PublicId, pedido with { Revisao = 2 }, Ct));
        _falsos.Avaliacoes.TemplateEmUsoAsync(5, Ct).Returns(true, false);
        await Recusado(() => Servico.RenderizarAsync(_template.PublicId, pedido, Ct));
        _falsos.Layouts.ExtracaoEmAndamentoAsync(5, Ct).Returns(true, false);
        await Recusado(() => Servico.RenderizarAsync(_template.PublicId, pedido, Ct));
        _motor.VerificarAgrupamento(default!, default)
            .ReturnsForAnyArgs(new ProblemaDeDesenho("agrupamento", "Colunas próximas."));
        var comProblemas = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.RenderizarAsync(_template.PublicId, pedido, Ct));

        Assert.Equal("conflito", revisao.Codigo);
        Assert.Equal("estado-invalido", comProblemas.Codigo);
        Assert.Equal(["Colunas próximas."], comProblemas.Errors!["documento"]);
        _falsos.Layouts.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Sem_job_a_versao_fica_como_falha()
    {
        Existente(DesenhosDeTeste.Padrao());
        _falsos.Fila.EnfileirarAsync(Arg.Any<NovoJob<RenderizarDesenhoParametros>>(), Ct)
            .ThrowsAsync(new InvalidOperationException("fila fora do ar"));
        VersaoLayout? versao = null;
        _falsos.Layouts.When(l => l.Adicionar(Arg.Any<VersaoLayout>())).Do(c => versao = c.Arg<VersaoLayout>());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => Servico.RenderizarAsync(_template.PublicId, new(1, "Motivo"), Ct));

        Assert.Equal(SituacaoLayout.Falhou, versao!.Situacao);
        await _falsos.Unidade.Received(2).SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Importar_copia_o_desenho_da_origem_com_a_marca_dela()
    {
        var origem = _falsos.Com(DesenhosDeTeste.Template(), 6);
        var doOrigem = new DesenhoLayout(6);
        doOrigem.Substituir(DesenhosDeTeste.Padrao(), importado: true, null, 0);
        _desenhos.ObterAsync(6, Ct).Returns(doOrigem);

        var resposta = await Servico.ImportarAsync(_template.PublicId, origem.PublicId, new(0), Ct);

        Assert.Equal((1, true), (resposta.Revisao, resposta.Importado));
        Assert.Equal((origem.PublicId, origem.CodigoQr), (resposta.ImportadoDe!.Id, resposta.ImportadoDe.CodigoQr));
        Assert.Equal(DesenhosDeTeste.Padrao().Elementos.Count, resposta.Documento.GetProperty("elementos").GetArrayLength());
        await _falsos.Auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Detalhe == "template 7: desenho importado"), Ct);
    }

    [Fact]
    public async Task Importar_sem_desenho_converte_o_layout_publicado_com_o_qr_da_regiao()
    {
        var origem = _falsos.Com(DesenhosDeTeste.Template(), 6);
        var layout = VersaoLayout.CargaInicial(
            origem, new ResumoLayout(2480, 3508, 20, 4, 0, 0, 0, new Area(200, 200, 600, 600)),
            new ArquivosDoLayout("origem/layout.json", "origem/ref.png", "h", null), DateTime.UtcNow, 1);
        _falsos.Layouts.PublicadaAsync(6, Ct).Returns(layout);
        _falsos.Arquivos.Gravados["origem/layout.json"] = "{}"u8.ToArray();
        _motor.LerGeometria("{}").Returns(new GeometriaGerada(23, [], [], [], new Area(200, 200, 600, 600)));
        _falsos.Posicoes.ListarAsync(6, Ct).Returns(
        [
            new PosicaoTemplate(6, new Posicao(CampoDoCartao.Qr, new Area(300, 300, 300, 300), null)),
            new PosicaoTemplate(6, new Posicao(CampoDoCartao.Turma, new Area(900, 900, 700, 60), 12)),
        ]);

        var resposta = await Servico.ImportarAsync(_template.PublicId, origem.PublicId, new(0), Ct);

        Assert.True(resposta.Importado);
        var elementos = resposta.Documento.GetProperty("elementos").EnumerateArray().ToList();
        var qr = elementos.Single(e => e.GetProperty("tipo").GetString() == "Qr");
        Assert.Equal(200, qr.GetProperty("x").GetInt32());
        var turma = elementos.Single(e => e.GetProperty("id").GetString() == "turma");
        Assert.Equal(900, turma.GetProperty("x").GetInt32());
    }

    [Fact]
    public async Task Importar_recusa_origem_sem_desenho_nem_layout_discursiva_ou_alheia()
    {
        var vazia = _falsos.Com(DesenhosDeTeste.Template(), 6);
        var discursiva = _falsos.Com(new Template(TipoTemplate.Discursivo, 9, "D", 20, 4, "discursivo-1.0"), 8);

        await Recusado(() => Servico.ImportarAsync(_template.PublicId, vazia.PublicId, new(0), Ct));
        await Recusado(() => Servico.ImportarAsync(_template.PublicId, discursiva.PublicId, new(0), Ct));
        var alheia = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.ImportarAsync(_template.PublicId, Guid.NewGuid(), new(0), Ct));

        Assert.Equal("nao-encontrado", alheia.Codigo);
    }

    [Fact]
    public async Task Previa_recusa_bolhas_demais_sem_desenhar()
    {
        Existente(DesenhosDeTeste.Documento(new ElementoGradeDeQuestoes("g1", 100, 100, 100, 100, 1, 10, 90, 90, 800)));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => Servico.PreviaAsync(_template.PublicId, Ct));

        Assert.Equal("estado-invalido", erro.Codigo);
        Assert.Contains("documento", erro.Errors!.Keys);
        _desenhista.DidNotReceiveWithAnyArgs().Desenhar(default!, default!, default!, default, default);
    }

    [Fact]
    public async Task Renderizacoes_juntas_no_indice_unico_sao_geracao_em_andamento()
    {
        Existente(DesenhosDeTeste.Padrao());
        _falsos.Unidade.SalvarAsync(Ct).ThrowsAsync(Erro.Duplicado("já existe"));

        await Recusado(() => Servico.RenderizarAsync(_template.PublicId, new(1, "Motivo"), Ct));

        Assert.Empty(_falsos.Arquivos.Gravados);
        await _falsos.Fila.DidNotReceiveWithAnyArgs().EnfileirarAsync<RenderizarDesenhoParametros>(default!, default);
    }

    [Fact]
    public async Task Primeiras_gravacoes_juntas_sao_conflito()
    {
        _falsos.Unidade.SalvarAsync(Ct).ThrowsAsync(Erro.Duplicado("já existe"));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.SalvarAsync(_template.PublicId, Pedido(0, DesenhosDeTeste.Padrao()), Ct));

        Assert.Equal("conflito", erro.Codigo);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Importar_layout_publicado_invalido_e_recusado_sem_gravar(bool ilegivel)
    {
        var origem = _falsos.Com(DesenhosDeTeste.Template(), 6);
        var layout = VersaoLayout.CargaInicial(
            origem, new ResumoLayout(2480, 3508, 20, 4, 0, 0, 0, new Area(200, 200, 600, 600)),
            new ArquivosDoLayout("origem/layout.json", "origem/ref.png", "h", null), DateTime.UtcNow, 1);
        _falsos.Layouts.PublicadaAsync(6, Ct).Returns(layout);
        _falsos.Arquivos.Gravados["origem/layout.json"] = "{}"u8.ToArray();
        _falsos.Posicoes.ListarAsync(6, Ct).Returns([]);
        if (ilegivel)
        {
            _motor.LerGeometria("{}").Throws(new InvalidDataException("JSON de layout inválido."));
        }
        else
        {
            // Questão sem alternativas: não há desenho que a represente.
            _motor.LerGeometria("{}").Returns(new GeometriaGerada(
                23, [new QuestaoGerada(1, [])], [], [], new Area(200, 200, 600, 600)));
        }

        await Recusado(() => Servico.ImportarAsync(_template.PublicId, origem.PublicId, new(0), Ct));

        _desenhos.DidNotReceiveWithAnyArgs().Adicionar(default!);
    }

    [Fact]
    public async Task Imagem_ausente_bloqueia_a_renderizacao_e_a_presente_e_copiada_para_a_versao()
    {
        var imagem = Guid.NewGuid();
        Existente(DesenhosDeTeste.Padrao(new ElementoImagem("img", 1800, 700, 100, 100, imagem)));
        var semArquivo = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.RenderizarAsync(_template.PublicId, new(1, "Motivo"), Ct));
        var pasta = $"clientes/{Falsos.Cliente}/templates/{_template.PublicId}/";
        _falsos.Arquivos.Gravados[$"{pasta}desenho/imagens/{imagem:N}.png"] = Imagens.Png(8, 8);
        _falsos.Layouts.UltimaVersaoAsync(5, Ct).Returns(0);

        await Servico.RenderizarAsync(_template.PublicId, new(1, "Motivo"), Ct);

        Assert.Contains("elementos.img", semArquivo.Errors!.Keys);
        Assert.Contains($"{pasta}layouts/v1/img-{imagem:N}.png", _falsos.Arquivos.Gravados.Keys);
    }

    [Fact]
    public async Task Fundo_escuro_medido_pelo_desenhista_e_problema()
    {
        var documento = DesenhosDeTeste.Padrao() with
        {
            Pagina = DocumentoDesenho.PaginaA4 with { Fundo = new FundoDaPagina(TipoDeFundo.Cor, "#ffffff") },
        };
        Existente(documento);
        _desenhista.MedirFundo(default!, default).ReturnsForAnyArgs(100);

        var resposta = await Servico.ObterAsync(_template.PublicId, Ct);

        Assert.Contains(resposta.Problemas, p => p.Codigo == "fundo-escuro");
    }

    private DesenhoLayout Existente(DocumentoDesenho documento)
    {
        var desenho = new DesenhoLayout(5);
        desenho.Salvar(documento, 0);
        _desenhos.ObterAsync(5, Ct).Returns(desenho);
        return desenho;
    }

    private static SalvarDesenhoRequest Pedido(int revisao, DocumentoDesenho documento)
    {
        using var json = JsonDocument.Parse(EsquemaDoDesenho.Serializar(documento));
        return new SalvarDesenhoRequest(revisao, json.RootElement.Clone());
    }

    private static async Task Recusado(Func<Task> acao)
        => Assert.Equal("estado-invalido", (await Assert.ThrowsAsync<ErroAplicacaoException>(acao)).Codigo);
}
