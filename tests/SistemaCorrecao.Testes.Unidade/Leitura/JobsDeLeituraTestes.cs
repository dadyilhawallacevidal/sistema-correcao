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
