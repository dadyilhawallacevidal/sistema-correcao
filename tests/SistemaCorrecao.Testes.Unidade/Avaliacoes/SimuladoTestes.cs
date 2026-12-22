using Xunit;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Testes.Unidade.Avaliacoes;

public sealed class SimuladoTestes
{
    private static Simulado Novo() => new(1, 7, "  Diagnóstica ", 2027, new DateOnly(2027, 3, 9), new DateOnly(2027, 3, 13));

    [Fact]
    public void Nasce_em_rascunho_e_ativo()
    {
        var simulado = Novo();

        Assert.Equal(SituacaoSimulado.Rascunho, simulado.Situacao);
        Assert.True(simulado.Ativo);
        Assert.Equal("Diagnóstica", simulado.Nome);
        Assert.Equal(7, simulado.Codigo);
    }

    [Fact]
    public void Fim_antes_do_inicio_e_recusado()
        => Assert.Throws<ArgumentException>(
            () => new Simulado(1, 1, "Prova", 2027, new DateOnly(2027, 3, 9), new DateOnly(2027, 3, 8)));

    [Theory]
    [InlineData(SituacaoSimulado.Rascunho, SituacaoSimulado.EmAplicacao, true)]
    [InlineData(SituacaoSimulado.Rascunho, SituacaoSimulado.Encerrado, false)]
    [InlineData(SituacaoSimulado.Rascunho, SituacaoSimulado.Rascunho, false)]
    [InlineData(SituacaoSimulado.EmAplicacao, SituacaoSimulado.Rascunho, true)]
    [InlineData(SituacaoSimulado.EmAplicacao, SituacaoSimulado.Encerrado, true)]
    [InlineData(SituacaoSimulado.EmAplicacao, SituacaoSimulado.EmAplicacao, false)]
    [InlineData(SituacaoSimulado.Encerrado, SituacaoSimulado.EmAplicacao, true)]
    [InlineData(SituacaoSimulado.Encerrado, SituacaoSimulado.Rascunho, false)]
    public void So_as_transicoes_da_tabela_valem(SituacaoSimulado de, SituacaoSimulado para, bool vale)
    {
        var simulado = Em(de);

        Assert.Equal(vale, simulado.PodeTransicionarPara(para));
        if (vale)
        {
            simulado.Transicionar(para);
            Assert.Equal(para, simulado.Situacao);
        }
        else
        {
            Assert.Throws<InvalidOperationException>(() => simulado.Transicionar(para));
        }
    }

    [Fact]
    public void Definir_turmas_mantem_as_que_ficam_e_informa_as_que_saem()
    {
        var simulado = Novo();
        simulado.DefinirTurmas([(1, 10), (2, 20)]);

        var removidas = simulado.DefinirTurmas([(2, 20), (3, 30), (3, 30)]);

        Assert.Equal([1], removidas);
        Assert.Equal([2, 3], simulado.Turmas.Select(t => t.TurmaId).Order());
        Assert.True(simulado.TemAsMesmasTurmas([3, 2]));
        Assert.False(simulado.TemAsMesmasTurmas([2]));
    }

    [Fact]
    public void Visivel_so_para_quem_tem_turma_na_unidade()
    {
        var simulado = Novo();
        simulado.DefinirTurmas([(1, 10)]);

        Assert.True(simulado.VisivelPara(null));
        Assert.True(simulado.VisivelPara(10));
        Assert.False(simulado.VisivelPara(20));
    }

    [Fact]
    public void Excluir_desativa()
    {
        var simulado = Novo();

        simulado.Excluir();

        Assert.False(simulado.Ativo);
    }

    private static Simulado Em(SituacaoSimulado situacao)
    {
        var simulado = Novo();
        if (situacao is not SituacaoSimulado.Rascunho)
        {
            simulado.Transicionar(SituacaoSimulado.EmAplicacao);
        }

        if (situacao is SituacaoSimulado.Encerrado)
        {
            simulado.Transicionar(SituacaoSimulado.Encerrado);
        }

        return simulado;
    }
}
