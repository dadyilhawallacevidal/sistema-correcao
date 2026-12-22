using NSubstitute;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Resultados;

public sealed class ResultadoServiceTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly IConsultaAvaliacoes _avaliacoes = Substitute.For<IConsultaAvaliacoes>();
    private readonly IConsultaCadastros _cadastros = Substitute.For<IConsultaCadastros>();
    private readonly IConsultaLeitura _leitura = Substitute.For<IConsultaLeitura>();
    private readonly IResultadoRepositorio _resultados = Substitute.For<IResultadoRepositorio>();
    private readonly IContextoAtual _contexto = Substitute.For<IContextoAtual>();
    private readonly ICorrecao _correcao = Substitute.For<ICorrecao>();
    private readonly IRecalculoPendente _pendente = Substitute.For<IRecalculoPendente>();
    private readonly SimuladoRef _simulado = new(1, Guid.NewGuid(), 7, "S", 2027, SituacaoSimulado.EmAplicacao, true);
    private readonly AlunoRef _aluno = new(
        10, Guid.NewGuid(), "A1", "Ana Exemplo", 100, SituacaoAluno.Ativo, true, DateTime.UtcNow);

    public ResultadoServiceTestes()
    {
        _contexto.UnidadeId.Returns((long?)null);
        _avaliacoes.SimuladoAsync(_simulado.PublicId, Ct).Returns(_simulado);
        _avaliacoes.ParticipanteAsync(1, 10, Ct).Returns(new ParticipanteRef(10, 100, 1));
        _cadastros.AlunoAsync(_aluno.PublicId, Ct).Returns(_aluno);
        _cadastros.TurmasPorIdAsync(default!, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<TurmaRef>>(
        [
            new(100, Guid.NewGuid(), 1, "5º ano", "B", Turno.Matutino, 2027, 1, Guid.NewGuid(), 1, "E.M. Monte Alegre",
                true, DateTime.UtcNow),
        ]));
        _leitura.CartoesValidosAsync(1, 10, Ct).Returns([]);
    }

    private ResultadoService Servico => new(
        new ParticipantesDoSimulado(_avaliacoes, _cadastros, _resultados, _contexto), _avaliacoes, _leitura, _resultados,
        Substitute.For<IPedidoDeCorrecaoRepositorio>(), _correcao, _pendente, Substitute.For<IRegistroAuditoria>(),
        _contexto);

    [Fact]
    public async Task Recalcular_consome_o_marcador_so_depois_de_entrar_na_fila()
    {
        _contexto.Usuario.Returns(new UsuarioAtual(1, Guid.NewGuid(), Perfil.AdminCliente, 1, "a@b.c"));
        _pendente.LerAsync(1, Ct).Returns(4);
        _correcao.SolicitarAsync(1, null, Ct)
            .Returns(Task.FromException<Guid>(new InvalidOperationException("fila fora do ar")), Task.FromResult(Guid.NewGuid()));

        await Assert.ThrowsAsync<InvalidOperationException>(() => Servico.RecalcularAsync(_simulado.PublicId, Ct));
        await _pendente.DidNotReceiveWithAnyArgs().ConcluirAsync(default, default, default);

        await Servico.RecalcularAsync(_simulado.PublicId, Ct);

        await _pendente.Received(1).ConcluirAsync(1, 4, Ct);
    }

    [Fact]
    public async Task Detalhe_consulta_so_o_aluno_pedido()
    {
        var detalhe = await Servico.ObterAsync(_simulado.PublicId, _aluno.PublicId, Ct);

        Assert.Equal(("Ana Exemplo", "5º ano B", "E.M. Monte Alegre", SituacaoResultado.SemCartao),
            (detalhe.Aluno.Nome, detalhe.TurmaNome, detalhe.UnidadeNome, detalhe.Situacao));
        await _resultados.Received(1).ObterAsync(1, 10, Ct);
        await _avaliacoes.DidNotReceiveWithAnyArgs().ParticipantesAsync(default, default);
        await _resultados.DidNotReceiveWithAnyArgs().ListarAsync(default, default);
        await _cadastros.DidNotReceiveWithAnyArgs().AlunosPorIdAsync(default!, default);
    }

    [Theory]
    [InlineData(SituacaoSimulado.Rascunho, null)]
    [InlineData(SituacaoSimulado.EmAplicacao, 2L)]
    public async Task Em_rascunho_ou_fora_da_unidade_o_detalhe_nao_existe(SituacaoSimulado situacao, long? unidade)
    {
        _avaliacoes.SimuladoAsync(_simulado.PublicId, Ct).Returns(_simulado with { Situacao = situacao });
        _contexto.UnidadeId.Returns(unidade);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Servico.ObterAsync(_simulado.PublicId, _aluno.PublicId, Ct));

        Assert.Equal(404, erro.Status);
    }
}
