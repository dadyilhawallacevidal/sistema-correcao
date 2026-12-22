using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Application.Services;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

/// <summary>A fila recusa o job depois do commit: nada pode ficar esperando um job que não existe.</summary>
public sealed class FalhaDeFilaTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly ILoteRepositorio _lotes = Substitute.For<ILoteRepositorio>();
    private readonly ICartaoRepositorio _cartoes = Substitute.For<ICartaoRepositorio>();
    private readonly IImagensDeCartao _imagens = Substitute.For<IImagensDeCartao>();
    private readonly IArmazenamentoArquivos _arquivos = Substitute.For<IArmazenamentoArquivos>();
    private readonly IFilaJobs _fila = Substitute.For<IFilaJobs>();
    private readonly IUnidadeDeTrabalho _trabalho = Substitute.For<IUnidadeDeTrabalho>();
    private readonly IConsultaAvaliacoes _avaliacoes = Substitute.For<IConsultaAvaliacoes>();
    private readonly IParticipacaoAvaliacoes _participacao = Substitute.For<IParticipacaoAvaliacoes>();
    private readonly IConsultaCadastros _cadastros = Substitute.For<IConsultaCadastros>();
    private readonly ICorrecao _correcao = Substitute.For<ICorrecao>();
    private readonly IContextoAtual _contexto = Substitute.For<IContextoAtual>();
    private readonly IClienteAtual _cliente = Substitute.For<IClienteAtual>();

    public FalhaDeFilaTestes()
    {
        _cliente.ObterAsync(Ct).Returns(new ClienteAtivo(Guid.NewGuid(), "cliente"));
        _contexto.TenantId.Returns(1L);
        _contexto.UnidadeId.Returns((long?)null);
        _contexto.Usuario.Returns(new UsuarioAtual(7, Guid.NewGuid(), default, null, "jti"));
        _avaliacoes.SimuladosPorIdAsync(Arg.Any<IReadOnlyCollection<long>>(), Ct).Returns([]);
        _imagens.Inspecionar(Arg.Any<Stream>()).Returns(new DocumentoPdf(2, 800));
        _arquivos.SalvarAsync(Arg.Any<string>(), Arg.Any<Stream>(), Ct)
            .Returns(new ArquivoArmazenado("chave", "application/pdf", 8, new string('a', 64)));
        _fila.EnfileirarAsync(Arg.Any<NovoJob<ParametrosProcessarLote>>(), Ct).Throws(new IOException("fila fora"));
        _fila.EnfileirarAsync(Arg.Any<NovoJob<ParametrosLerCartao>>(), Ct).Throws(new IOException("fila fora"));
    }

    private AcessoALeitura Acesso => new(
        _cartoes, Substitute.For<IReferenciasDaLeitura>(), _avaliacoes, _cadastros,
        Substitute.For<IRegistroAuditoria>(), _contexto);

    private LoteService Lotes => new(
        _lotes, _cartoes, Substitute.For<IReferenciasDaLeitura>(), _imagens, _arquivos,
        Substitute.For<ISequenciaTenant>(), _fila, _trabalho, _avaliacoes,
        Options.Create(new LimitesDeEnvio()), Acesso, _cliente);

    private AcaoDeCartaoService Acoes => new(
        _cartoes, Substitute.For<IAlertaRepositorio>(), _trabalho, _fila, _avaliacoes, _participacao, _cadastros,
        _correcao, Acesso);

    private static NovoEnvio Envio() => new(
        null, null, [new ArquivoDoEnvio("turma.pdf", 8, false, () => new MemoryStream("%PDF-1.4"u8.ToArray()))]);


    private Cartao CartaoLido(long? aluno = 3)
    {
        var cartao = new Cartao(1, 1, 1, 1, 1, 7, "pagina.png");
        cartao.IniciarLeitura();
        cartao.ConcluirLeitura(
            new Identificacao(SimuladoId: 7, AlunoId: aluno), EstadoCartao.Lido, aluno, null, null);
        _cartoes.ObterAsync(cartao.PublicId, null, Ct).Returns(cartao);
        return cartao;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Envio_que_nao_chega_a_fila_deixa_o_lote_em_falha(bool falhaNoArmazenamento)
    {
        Lote? lote = null;
        _lotes.When(l => l.Adicionar(Arg.Any<Lote>())).Do(c => lote = c.Arg<Lote>());
        if (falhaNoArmazenamento)
        {
            _arquivos.SalvarAsync(Arg.Any<string>(), Arg.Any<Stream>(), Ct).Throws(new IOException("disco cheio"));
        }

        await Assert.ThrowsAsync<IOException>(() => Lotes.EnviarAsync(Envio(), Ct));

        Assert.Equal(FaseLote.Falhou, lote!.Fase);
        await _trabalho.Received().SalvarAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Reprocesso_do_lote_que_nao_chega_a_fila_deixa_os_cartoes_reprocessaveis()
    {
        var lote = new Lote(1, "L-20270309-001", null, null, 7, 1);
        lote.IniciarLeitura();
        var cartao = CartaoLido();
        _lotes.ObterAsync(lote.PublicId, null, 7, Ct).Returns(lote);
        _lotes.ArquivosAsync(lote.Id, Ct).Returns([]);
        _cartoes.DoLoteAsync(lote.Id, Ct).Returns([cartao]);

        await Assert.ThrowsAsync<IOException>(
            () => Lotes.ReprocessarAsync(lote.PublicId, new([EstadoCartao.Lido], "Conferir."), Ct));

        Assert.Equal((FaseLote.Falhou, EstadoCartao.Erro), (lote.Fase, cartao.Estado));
    }

    [Fact]
    public async Task Reprocesso_do_cartao_que_nao_chega_a_fila_deixa_o_cartao_em_erro()
    {
        var cartao = CartaoLido();

        await Assert.ThrowsAsync<IOException>(() => Acoes.ReprocessarAsync(cartao.PublicId, new("Conferir."), Ct));

        Assert.Equal(EstadoCartao.Erro, cartao.Estado);
        await _trabalho.Received().SalvarAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Identificacao_que_nao_chega_a_fila_deixa_o_cartao_em_erro_e_corrige_quem_o_perdeu()
    {
        var cartao = CartaoLido();
        var simulado = new SimuladoRef(7, Guid.NewGuid(), 7, "Prova", 2027, SituacaoSimulado.EmAplicacao, true);
        var aluno = new AlunoRef(4, Guid.NewGuid(), "M4", "Aluno", 10, SituacaoAluno.Ativo, true, DateTime.UtcNow);
        _avaliacoes.SimuladoAsync(simulado.PublicId, Ct).Returns(simulado);
        _cadastros.AlunoAsync(aluno.PublicId, Ct).Returns(aluno);
        _cadastros.TurmasPorIdAsync(Arg.Any<IReadOnlyCollection<long>>(), Ct).Returns(
        [
            new TurmaRef(10, Guid.NewGuid(), 1, "5º ano", "A", Turno.Matutino, 2027, 100, Guid.NewGuid(), 1, "Escola", true, DateTime.UtcNow),
        ]);
        _participacao.GarantirParticipanteAsync(7, 4, 10, 100, Ct).Returns(new ParticipanteRef(4, 10, 100));

        await Assert.ThrowsAsync<IOException>(() => Acoes.IdentificarAsync(
            cartao.PublicId, new(simulado.PublicId, aluno.PublicId, cartao.Versao), Ct));

        Assert.Equal((EstadoCartao.Erro, 4L), (cartao.Estado, cartao.AlunoId));
        await _correcao.Received(1).SolicitarAsync(7, 3, Ct);
    }
}
