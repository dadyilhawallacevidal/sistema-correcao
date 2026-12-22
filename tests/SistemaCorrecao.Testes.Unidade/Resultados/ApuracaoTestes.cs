using NSubstitute;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Application.Jobs;
using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Domain;
using SistemaCorrecao.Templates.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Resultados;

public sealed class ApuracaoTestes
{
    private const long Simulado = 1;

    private readonly IConsultaAvaliacoes _avaliacoes = Substitute.For<IConsultaAvaliacoes>();
    private readonly IConsultaLeitura _leitura = Substitute.For<IConsultaLeitura>();
    private readonly IConsultaTemplates _templates = Substitute.For<IConsultaTemplates>();
    private readonly IResultadoRepositorio _resultados = Substitute.For<IResultadoRepositorio>();
    private readonly IPedidoDeCorrecaoRepositorio _pedidos = Substitute.For<IPedidoDeCorrecaoRepositorio>();
    private readonly IUnidadeDeTrabalho _unidadeDeTrabalho = Substitute.For<IUnidadeDeTrabalho>();
    private readonly IContextoAtual _contexto = Substitute.For<IContextoAtual>();
    private readonly List<Resultado> _gravados = [];
    private readonly IReadOnlyList<PedidoLido> _lidos = [new(5, 3)];

    public ApuracaoTestes()
    {
        _contexto.TenantId.Returns(9);
        _unidadeDeTrabalho.EmTransacaoAsync(Arg.Any<Func<Task<Apuracao>>>(), Arg.Any<CancellationToken>())
            .Returns(c => c.ArgAt<Func<Task<Apuracao>>>(0)());
        _avaliacoes.ProvaAsync(Simulado, default).ReturnsForAnyArgs(Provas.De("ABCD"));
        _avaliacoes.ParticipantesAsync(Simulado, default).ReturnsForAnyArgs(
            Task.FromResult<IReadOnlyList<ParticipanteRef>>([new(10, 20, 30), new(11, 21, 31)]));
        _templates.TemplatePorIdAsync(default, default).ReturnsForAnyArgs(
            new TemplateRef(2, Guid.NewGuid(), TipoTemplate.Prova, 34, "M", 4, 4, "1.2", SituacaoTemplate.Ativo, true, 3));
        _pedidos.LerAsync(default, default, default).ReturnsForAnyArgs(Task.FromResult(_lidos));
        _resultados.When(r => r.Adicionar(Arg.Any<Resultado>())).Do(c => _gravados.Add(c.Arg<Resultado>()));
    }

    private ApuracaoService Servico => new(
        _avaliacoes, _leitura, _templates, _resultados, _pedidos, _unidadeDeTrabalho, _contexto, TimeProvider.System);

    private void Cartoes(params CartaoValido[] cartoes)
        => _leitura.CartoesValidosAsync(default, default, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<CartaoValido>>(cartoes));

    [Fact]
    public async Task Grava_um_resultado_por_cartao_com_a_fotografia_do_participante()
    {
        Cartoes(Provas.Cartao("ABCD", alunoId: 10, id: 100), Provas.Cartao("AB--", alunoId: 11, id: 101));

        var feito = await Servico.ApurarAsync(Simulado, null, default);

        Assert.Equal(new Apuracao(2, 0), feito);
        Assert.Equal([10m, 5m], _gravados.Select(r => r.Nota!.Value));
        var primeiro = _gravados[0];
        Assert.Equal((9, Simulado, 10, 100, 20, 30),
            (primeiro.TenantId, primeiro.SimuladoId, primeiro.AlunoId, primeiro.CartaoId, primeiro.TurmaId, primeiro.UnidadeId));
        Assert.Equal(CorretorDeCartao.VersaoDoGabarito(Provas.De("ABCD")), primeiro.VersaoGabarito);
        Assert.Equal(4, primeiro.Questoes.Count);
        Assert.Single(primeiro.Disciplinas);
    }

    [Fact]
    public async Task Trava_antes_de_ler_apaga_antes_de_gravar_e_so_entao_marca_o_pedido_lido()
    {
        Cartoes(Provas.Cartao("ABCD", alunoId: 10));

        await Servico.ApurarAsync(Simulado, 10, default);

        Received.InOrder(() =>
        {
            _resultados.BloquearSimuladoAsync(Simulado, Arg.Any<CancellationToken>());
            _pedidos.LerAsync(Simulado, 10, Arg.Any<CancellationToken>());
            _leitura.CartoesValidosAsync(Simulado, 10, Arg.Any<CancellationToken>());
            _resultados.RemoverAsync(Simulado, 10, Arg.Any<CancellationToken>());
            _resultados.Adicionar(Arg.Any<Resultado>());
            _pedidos.MarcarAtendidosAsync(_lidos, Arg.Any<CancellationToken>());
            _unidadeDeTrabalho.SalvarAsync(Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Recalcular_de_novo_grava_o_mesmo_resultado()
    {
        Cartoes(Provas.Cartao("AB*-", alunoId: 10));

        await Servico.ApurarAsync(Simulado, null, default);
        await Servico.ApurarAsync(Simulado, null, default);

        Assert.Equal(2, _gravados.Count);
        Assert.Equal(
            (_gravados[0].Nota, _gravados[0].Acertos, _gravados[0].Rasuras, _gravados[0].VersaoGabarito),
            (_gravados[1].Nota, _gravados[1].Acertos, _gravados[1].Rasuras, _gravados[1].VersaoGabarito));
        await _resultados.Received(2).RemoverAsync(Simulado, null, Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(EstadoCartao.Descartado)]
    [InlineData(EstadoCartao.Duplicado)]
    [InlineData(EstadoCartao.NaoIdentificado)]
    public async Task Cartao_que_nao_vale_so_apaga_o_resultado(EstadoCartao estado)
    {
        Cartoes(Provas.Cartao("ABCD", estado, alunoId: 10));

        var feito = await Servico.ApurarAsync(Simulado, 10, default);

        Assert.Equal(new Apuracao(0, 0), feito);
        Assert.Empty(_gravados);
        await _resultados.Received(1).RemoverAsync(Simulado, 10, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Cartao_sem_participante_conta_como_falha()
    {
        Cartoes(Provas.Cartao("ABCD", alunoId: 99));

        Assert.Equal(new Apuracao(1, 1), await Servico.ApurarAsync(Simulado, null, default));
        Assert.Empty(_gravados);
    }

    [Fact]
    public async Task Sem_prova_a_falha_e_permanente_e_nada_e_apagado()
    {
        _avaliacoes.ProvaAsync(Simulado, default).ReturnsForAnyArgs(Task.FromResult<ProvaRef?>(null));

        await Assert.ThrowsAsync<FalhaPermanenteException>(() => Servico.ApurarAsync(Simulado, null, default));

        await _resultados.DidNotReceiveWithAnyArgs().RemoverAsync(default, default, default);
    }

    [Fact]
    public async Task Sem_template_a_falha_e_permanente()
    {
        _templates.TemplatePorIdAsync(default, default).ReturnsForAnyArgs(Task.FromResult<TemplateRef?>(null));
        Cartoes();

        await Assert.ThrowsAsync<FalhaPermanenteException>(() => Servico.ApurarAsync(Simulado, null, default));
    }

    [Fact]
    public async Task Job_informa_o_progresso_e_ao_desistir_marca_o_pedido()
    {
        var apuracao = Substitute.For<IApuracaoDeResultados>();
        apuracao.ApurarAsync(Simulado, 10, default).ReturnsForAnyArgs(new Apuracao(3, 1));
        var job = new CorrigirSimuladoJob(apuracao, _pedidos);
        var contexto = Substitute.For<IContextoJob>();

        await job.ExecutarAsync(new(Simulado, 10), contexto, default);
        await job.AoFalharAsync(new(Simulado, 10), contexto, default);

        await contexto.Received(1).DefinirTotalAsync(3, Arg.Any<CancellationToken>());
        await contexto.Received(1).AvancarAsync(3, 1, Arg.Any<CancellationToken>());
        await _pedidos.Received(1).MarcarAtendidosAsync(_lidos, Arg.Any<CancellationToken>());
    }
}

public sealed class CorrecaoServiceTestes
{
    private readonly IConsultaAvaliacoes _avaliacoes = Substitute.For<IConsultaAvaliacoes>();
    private readonly IPedidoDeCorrecaoRepositorio _pedidos = Substitute.For<IPedidoDeCorrecaoRepositorio>();
    private readonly IFilaJobs _fila = Substitute.For<IFilaJobs>();
    private readonly SimuladoRef _simulado = new(1, Guid.NewGuid(), 7, "S", 2027, SituacaoSimulado.EmAplicacao, true);

    private CorrecaoService Servico => new(_avaliacoes, _pedidos, _fila);

    [Theory]
    [InlineData(null, PedidoDeCorrecao.SimuladoInteiro)]
    [InlineData(42L, 42L)]
    public async Task Registra_o_pedido_antes_de_enfileirar_reaproveitando_o_que_esta_na_fila(long? aluno, long alvo)
    {
        _avaliacoes.SimuladosPorIdAsync(default!, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<SimuladoRef>>([_simulado]));
        var job = Guid.NewGuid();
        NovoJob<CorrigirSimuladoParametros>? enfileirado = null;
        _fila.EnfileirarAsync(Arg.Do<NovoJob<CorrigirSimuladoParametros>>(j => enfileirado = j), Arg.Any<CancellationToken>())
            .Returns(job);

        Assert.Equal(job, await Servico.SolicitarAsync(1, aluno, default));

        Received.InOrder(() =>
        {
            _pedidos.RegistrarAsync(1, alvo, Arg.Any<CancellationToken>());
            _fila.EnfileirarAsync(Arg.Any<NovoJob<CorrigirSimuladoParametros>>(), Arg.Any<CancellationToken>());
        });
        Assert.Equal(TipoJob.CorrigirSimulado, enfileirado!.Tipo);
        Assert.Equal(("Simulado", _simulado.PublicId), (enfileirado.ReferenciaTipo, enfileirado.ReferenciaId));
        Assert.Equal(new CorrigirSimuladoParametros(1, aluno), enfileirado.Parametros);
        Assert.True(enfileirado.ReaproveitarNaFila);
    }

    [Fact]
    public async Task Simulado_que_nao_e_do_cliente_nao_enfileira()
    {
        _avaliacoes.SimuladosPorIdAsync(default!, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<SimuladoRef>>([]));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => Servico.SolicitarAsync(1, null, default));

        Assert.Equal(404, erro.Status);
        await _fila.DidNotReceiveWithAnyArgs().EnfileirarAsync<CorrigirSimuladoParametros>(default!, default);
        await _pedidos.DidNotReceiveWithAnyArgs().RegistrarAsync(default, default, default);
    }
}
