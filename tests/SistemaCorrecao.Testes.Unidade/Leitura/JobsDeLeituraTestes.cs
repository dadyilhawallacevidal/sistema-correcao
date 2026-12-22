using NSubstitute;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

public sealed class JobsDeLeituraTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly ICartaoRepositorio _cartoes = Substitute.For<ICartaoRepositorio>();
    private readonly IProcessamentoDeCartao _processamento = Substitute.For<IProcessamentoDeCartao>();
    private readonly ICorrecao _correcao = Substitute.For<ICorrecao>();
    private readonly IUnidadeDeTrabalho _trabalho = Substitute.For<IUnidadeDeTrabalho>();

    private LerCartaoJob Ler => new(_cartoes, _processamento, _correcao, _trabalho);

    private Cartao CartaoNaFila()
    {
        var cartao = new Cartao(1, 1, 1, 1, 1, 7, "pagina.png");
        _cartoes.ObterAsync(cartao.PublicId, null, Ct).Returns(cartao);
        return cartao;
    }

    [Theory]
    [InlineData(EstadoCartao.Lido)]
    [InlineData(EstadoCartao.Revisado)]
    [InlineData(EstadoCartao.RequerRevisao)]
    [InlineData(EstadoCartao.Duplicado)]
    public async Task Nova_tentativa_depois_de_gravar_a_leitura_repede_a_correcao(EstadoCartao estado)
    {
        var cartao = CartaoNaFila();
        cartao.IniciarLeitura();
        cartao.ConcluirLeitura(
            new Identificacao(SimuladoId: 7, AlunoId: 3), estado,
            estado == EstadoCartao.Duplicado ? null : 3, null, null);

        await RepetirAsync(new(cartao.PublicId));

        await _correcao.Received(1).SolicitarAsync(7, 3, Ct);
    }

    [Fact]
    public async Task Nova_tentativa_repede_a_correcao_de_quem_perdeu_o_cartao()
    {
        var cartao = CartaoNaFila();
        cartao.IniciarLeitura();
        cartao.ConcluirLeitura(new Identificacao(SimuladoId: 7), EstadoCartao.NaoIdentificado, null, null, null);

        await RepetirAsync(new(cartao.PublicId, SimuladoAnterior: 7, AlunoAnterior: 3));

        await _correcao.Received(1).SolicitarAsync(7, 3, Ct);
    }

    private Task RepetirAsync(ParametrosLerCartao parametros)
    {
        var contexto = Substitute.For<IContextoJob>();
        contexto.Tentativa.Returns(2);
        return Ler.ExecutarAsync(parametros, contexto, Ct);
    }

    [Fact]
    public async Task Falha_na_leitura_com_o_simulado_fora_de_aplicacao_nao_marca_erro_no_cartao_mantido()
    {
        var cartao = CartaoNaFila();
        _processamento.ManterSeForaDeAplicacaoAsync(cartao, Ct).Returns(true);

        await Ler.AoFalharAsync(new(cartao.PublicId), Substitute.For<IContextoJob>(), Ct);

        Assert.NotEqual(EstadoCartao.Erro, cartao.Estado);
        await _correcao.DidNotReceiveWithAnyArgs().SolicitarAsync(default, default, default);
    }
}
