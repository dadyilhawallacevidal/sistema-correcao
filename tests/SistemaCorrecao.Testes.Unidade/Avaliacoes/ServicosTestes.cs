using NSubstitute;
using SistemaCorrecao.Avaliacoes.Application.Jobs;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Avaliacoes.Application.Services;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Avaliacoes;

public sealed class ServicosTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly ISimuladoRepositorio _simulados = Substitute.For<ISimuladoRepositorio>();
    private readonly IProvaRepositorio _provas = Substitute.For<IProvaRepositorio>();
    private readonly IParticipanteRepositorio _participantes = Substitute.For<IParticipanteRepositorio>();
    private readonly IDocumentoRepositorio _documentos = Substitute.For<IDocumentoRepositorio>();
    private readonly IConsultaCadastros _cadastros = Substitute.For<IConsultaCadastros>();
    private readonly IConsultaTemplates _templates = Substitute.For<IConsultaTemplates>();
    private readonly IConsultaLeitura _leitura = Substitute.For<IConsultaLeitura>();
    private readonly ICorrecao _correcao = Substitute.For<ICorrecao>();
    private readonly IUnidadeDeTrabalho _trabalho = Substitute.For<IUnidadeDeTrabalho>();
    private readonly IRegistroAuditoria _auditoria = Substitute.For<IRegistroAuditoria>();
    private readonly IContextoAtual _contexto = Substitute.For<IContextoAtual>();

    private readonly Simulado _simulado = new(1, 1, "Prova", 2027, new DateOnly(2027, 3, 9), new DateOnly(2027, 3, 13));

    public ServicosTestes()
    {
        _contexto.TenantId.Returns(1L);
        _contexto.UnidadeId.Returns((long?)null);
        _contexto.Usuario.Returns(new UsuarioAtual(7, Guid.NewGuid(), default, null, "jti"));
        _simulado.DefinirTurmas([(10, 100)]);
        _simulados.ObterAsync(_simulado.PublicId, Arg.Any<CancellationToken>()).Returns(_simulado);
        _documentos.ListarAsync(Arg.Any<long>(), Arg.Any<CancellationToken>()).Returns([]);
        _leitura.CartoesLidosAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<long, int>());
        _leitura.PendenciasAsync(Arg.Any<long>(), Arg.Any<long?>(), Arg.Any<CancellationToken>()).Returns(new PendenciasDeLeitura(0, 0, 0));
    }

    private SimuladoService Simulados => new(
        new AcessoAoSimulado(_simulados, _contexto), _simulados, _provas, _participantes, _documentos, _cadastros,
        _templates, _leitura, Substitute.For<ISequenciaTenant>(), _trabalho, Substitute.For<IArmazenamentoArquivos>(),
        _auditoria, _contexto);

    private ProvaService Provas => new(
        new AcessoAoSimulado(_simulados, _contexto), _provas, _documentos, _templates, _leitura, _correcao,
        Substitute.For<INomesDeUsuarios>(), _trabalho, _auditoria, _contexto, TimeProvider.System);

    private static TemplateRef Template(int questoes = 2, int alternativas = 4)
        => new(5, Guid.NewGuid(), TipoTemplate.Prova, 34, "Modelo", questoes, alternativas, "1", SituacaoTemplate.Ativo, true, 9);

    private Prova ProvaPronta(char? segunda = 'B', decimal? peso = null)
    {
        var prova = new Prova(1, _simulado.Id);
        prova.Definir(5, 4,
        [
            new DadosDaQuestao(1, 'A', "Matemática", null, peso, false),
            new DadosDaQuestao(2, segunda, "Português", null, peso, false),
        ]);
        _provas.ObterDoSimuladoAsync(_simulado.Id, Arg.Any<CancellationToken>()).Returns(prova);
        _templates.TemplatePorIdAsync(5, Arg.Any<CancellationToken>()).Returns(Template());
        return prova;
    }

    private void Alunos(params (SituacaoAluno Situacao, bool Ativo)[] alunos)
        => _cadastros.AlunosDasTurmasAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>())
            .Returns([.. alunos.Select((a, i) => new AlunoRef(
                i + 1, Guid.NewGuid(), $"M{i}", $"Aluno {i}", 10, a.Situacao, a.Ativo, DateTime.UtcNow))]);

    private Task<SituacaoResponse> TransicionarAsync(SituacaoSimulado para, bool? confirmar = null)
        => Simulados.TransicionarAsync(_simulado.PublicId, new TransicaoRequest(para, confirmar), Ct);

    private Task<QuestaoAlteradaResponse> AlterarAsync(int numero, AtualizarQuestaoRequest request)
        => Provas.AtualizarQuestaoAsync(_simulado.PublicId, numero, request, Ct);

    private static async Task<ErroAplicacaoException> ErroAsync(Func<Task> acao)
        => await Assert.ThrowsAsync<ErroAplicacaoException>(acao);

    [Fact]
    public async Task Nao_inicia_com_gabarito_incompleto_nem_salva()
    {
        ProvaPronta(segunda: null);

        var erro = await ErroAsync(() => TransicionarAsync(SituacaoSimulado.EmAplicacao));

        Assert.Equal((409, SituacaoSimulado.Rascunho), (erro.Status, _simulado.Situacao));
        await _trabalho.DidNotReceive().SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Nao_inicia_com_turma_sem_aluno_elegivel()
    {
        ProvaPronta();
        Alunos((SituacaoAluno.Transferido, true), (SituacaoAluno.Ativo, false));

        var erro = await ErroAsync(() => TransicionarAsync(SituacaoSimulado.EmAplicacao));

        Assert.Equal(409, erro.Status);
    }

    [Fact]
    public async Task Inicia_e_audita_a_transicao()
    {
        ProvaPronta();
        Alunos((SituacaoAluno.Deficiente, true));

        var resposta = await TransicionarAsync(SituacaoSimulado.EmAplicacao);

        Assert.Equal(SituacaoSimulado.EmAplicacao, resposta.Situacao);
        await _auditoria.Received(1).RegistrarAsync(
            Arg.Is<EventoAuditoria>(e => e.Tipo == TiposAuditoria.TransicaoDeSimulado), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Com_cartao_lido_nao_volta_a_rascunho()
    {
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        _leitura.CartoesLidosAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<long, int> { [_simulado.Id] = 1 });

        var erro = await ErroAsync(() => TransicionarAsync(SituacaoSimulado.Rascunho));

        Assert.Equal(409, erro.Status);
    }

    [Fact]
    public async Task Encerrar_com_pendencia_pede_confirmacao()
    {
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        _leitura.PendenciasAsync(_simulado.Id, Arg.Any<long?>(), Arg.Any<CancellationToken>()).Returns(new PendenciasDeLeitura(1, 2, 0));

        var erro = await ErroAsync(() => TransicionarAsync(SituacaoSimulado.Encerrado));

        Assert.Equal(("pendencias", "Há 1 cartão em revisão, 2 alertas abertos."), (erro.Codigo, erro.Titulo));
        var confirmado = await TransicionarAsync(SituacaoSimulado.Encerrado, confirmar: true);
        Assert.Equal(SituacaoSimulado.Encerrado, confirmado.Situacao);
    }

    [Theory]
    [InlineData(SituacaoSimulado.Encerrado)]
    [InlineData(SituacaoSimulado.Rascunho)]
    public async Task Com_leitura_em_andamento_nao_encerra_nem_volta_a_rascunho(SituacaoSimulado para)
    {
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        _leitura.LeituraEmAndamentoAsync(_simulado.Id, Arg.Any<CancellationToken>()).Returns(true);

        // Não é pendência que se confirme.
        var erro = await ErroAsync(() => TransicionarAsync(para, confirmar: true));

        Assert.Equal((409, "pendencias", SituacaoSimulado.EmAplicacao), (erro.Status, erro.Codigo, _simulado.Situacao));
        await _trabalho.DidNotReceive().SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Restrito_a_unidade_nao_escreve()
    {
        _contexto.UnidadeId.Returns(100L);

        Assert.Equal(403, (await ErroAsync(() => Simulados.ExcluirAsync(_simulado.PublicId, Ct))).Status);
        Assert.Equal(403, (await ErroAsync(() => TransicionarAsync(SituacaoSimulado.EmAplicacao))).Status);
        Assert.True(_simulado.Ativo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(100L)]
    public async Task Detalhe_conta_cartoes_e_pendencias_so_na_unidade_de_quem_pede(long? unidade)
    {
        _contexto.UnidadeId.Returns(unidade);
        _cadastros.TurmasPorIdAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<CancellationToken>()).Returns([]);
        _participantes.ContarPorTurmaAsync(Arg.Any<IReadOnlyCollection<long>>(), unidade, Arg.Any<CancellationToken>())
            .Returns([]);
        Alunos();
        _leitura.CartoesLidosAsync(Arg.Any<IReadOnlyCollection<long>>(), unidade, Arg.Any<CancellationToken>())
            .Returns(new Dictionary<long, int> { [_simulado.Id] = 4 });
        _leitura.PendenciasAsync(_simulado.Id, unidade, Arg.Any<CancellationToken>())
            .Returns(new PendenciasDeLeitura(2, 1, 0));

        var resposta = await Simulados.ObterAsync(_simulado.PublicId, Ct);

        Assert.Equal((4, 2), (resposta.CartoesLidos, resposta.PendenciasRevisao));
        await _leitura.Received(1).PendenciasAsync(_simulado.Id, unidade, Arg.Any<CancellationToken>());
        await _leitura.Received(1)
            .CartoesLidosAsync(Arg.Any<IReadOnlyCollection<long>>(), unidade, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task So_rascunho_e_excluido_e_repetir_nao_grava()
    {
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        Assert.Equal(409, (await ErroAsync(() => Simulados.ExcluirAsync(_simulado.PublicId, Ct))).Status);
        _simulado.Transicionar(SituacaoSimulado.Rascunho);

        await Simulados.ExcluirAsync(_simulado.PublicId, Ct);
        await Simulados.ExcluirAsync(_simulado.PublicId, Ct);

        Assert.False(_simulado.Ativo);
        await _trabalho.Received(1).SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Prova_incompativel_com_o_template_aponta_as_duas_quantidades()
    {
        var template = Template(questoes: 20, alternativas: 5);
        _templates.TemplateAsync(template.PublicId, Arg.Any<CancellationToken>()).Returns(template);
        var request = new SalvarProvaRequest(template.PublicId, 4, 1, [new QuestaoRequest(1, "A", "Matemática", null, null, false)]);

        var erro = await ErroAsync(() => Provas.SalvarAsync(_simulado.PublicId, request, Ct));

        Assert.Equal(["qtdAlternativas", "qtdQuestoes"], erro.Errors!.Keys.Order());
    }

    [Fact]
    public async Task Alterar_em_aplicacao_exige_motivo()
    {
        ProvaPronta();
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);

        var erro = await ErroAsync(() => AlterarAsync(1, new AtualizarQuestaoRequest { Anulada = true }));

        Assert.Equal((400, "motivo"), (erro.Status, Assert.Single(erro.Errors!).Key));
    }

    [Fact]
    public async Task Alterar_com_cartoes_lidos_grava_historico_e_pede_recalculo()
    {
        var prova = ProvaPronta();
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        _leitura.CartoesLidosAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<long, int> { [_simulado.Id] = 3 });
        var job = Guid.NewGuid();
        _correcao.SolicitarAsync(_simulado.Id, null, Arg.Any<CancellationToken>()).Returns(job);

        var resposta = await AlterarAsync(2, new AtualizarQuestaoRequest { Gabarito = "c", Anulada = true, Motivo = "Recurso aceito" });

        Assert.Equal((job, "C", true), (resposta.JobId, resposta.Questao.Gabarito, resposta.Questao.Anulada));
        Assert.Equal('C', prova.Questao(2)!.Dados.Gabarito);
        _provas.Received(1).Adicionar(Arg.Is<IEnumerable<ProvaQuestaoHistorico>>(h => h.Count() == 2));
    }

    [Fact]
    public async Task Recalculo_que_nao_entrou_na_fila_fica_pendente_e_o_proximo_patch_pede_de_novo()
    {
        var prova = ProvaPronta();
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        _leitura.CartoesLidosAsync(Arg.Any<IReadOnlyCollection<long>>(), Arg.Any<long?>(), Arg.Any<CancellationToken>())
            .Returns(new Dictionary<long, int> { [_simulado.Id] = 3 });
        var job = Guid.NewGuid();
        _correcao.SolicitarAsync(_simulado.Id, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Guid>(new InvalidOperationException("fila fora do ar")), Task.FromResult(job));
        var alteracao = new AtualizarQuestaoRequest { Gabarito = "c", Motivo = "Recurso aceito" };

        await Assert.ThrowsAsync<InvalidOperationException>(() => AlterarAsync(2, alteracao));
        Assert.True(prova.RecalculoPendente);
        await _provas.DidNotReceiveWithAnyArgs().ConcluirRecalculoAsync(default, default, default);

        // O mesmo PATCH, repetido: já não muda nada, mas consome o marcador.
        var resposta = await AlterarAsync(2, alteracao);

        Assert.Equal(job, resposta.JobId);
        await _trabalho.Received(1).SalvarAsync(Arg.Any<CancellationToken>());
        await _provas.Received(1).ConcluirRecalculoAsync(_simulado.Id, prova.Revisao, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Alterar_no_rascunho_sem_motivo_nao_grava_historico_nem_recalcula()
    {
        ProvaPronta();

        var resposta = await AlterarAsync(1, new AtualizarQuestaoRequest { Gabarito = null });

        Assert.Equal((null, (Guid?)null), (resposta.Questao.Gabarito, resposta.JobId));
        _provas.DidNotReceive().Adicionar(Arg.Any<IEnumerable<ProvaQuestaoHistorico>>());
        await _correcao.DidNotReceiveWithAnyArgs().SolicitarAsync(default, default, default);
    }

    [Fact]
    public async Task Alteracao_sem_mudanca_nao_grava()
    {
        ProvaPronta();

        await AlterarAsync(1, new AtualizarQuestaoRequest { Gabarito = "a" });

        await _trabalho.DidNotReceive().SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Em_aplicacao_nao_cria_nem_remove_peso()
    {
        ProvaPronta(peso: 1);
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);

        var erro = await ErroAsync(() => AlterarAsync(1, new AtualizarQuestaoRequest { Peso = null, Motivo = "Ajuste de peso" }));

        Assert.Equal("peso", Assert.Single(erro.Errors!).Key);
    }

    [Fact]
    public async Task Job_de_simulado_encerrado_falha_de_vez_sem_gerar_nada()
    {
        _simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        _simulado.Transicionar(SituacaoSimulado.Encerrado);
        _simulados.ObterPorIdAsync(3, Arg.Any<CancellationToken>()).Returns(_simulado);
        var gerador = Substitute.For<IGeradorDeDocumentos>();
        var job = new GerarDocumentosJob(
            _simulados, _provas, _participantes, _documentos, _cadastros, _templates, _leitura,
            Substitute.For<IParticipacaoAvaliacoes>(), gerador, Substitute.For<IArmazenamentoArquivos>(),
            Substitute.For<IClienteAtual>(), _trabalho, _contexto, TimeProvider.System);

        await Assert.ThrowsAsync<FalhaPermanenteException>(() => job.ExecutarAsync(
            new GerarDocumentosParametros(3, TipoDocumento.Cartoes, [10]), Substitute.For<IContextoJob>(), Ct));

        Assert.Empty(gerador.ReceivedCalls());
    }
}
