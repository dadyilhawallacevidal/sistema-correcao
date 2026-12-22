using Xunit;
using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Testes.Unidade.Resultados;

public sealed class AgregadorDeResultadosTestes
{
    private static Resultado Corrigido(decimal nota, decimal maxima = 10, params (string Nome, decimal Nota)[] disciplinas)
        => Criar(new Correcao(
            SituacaoResultado.Corrigido, null, nota, maxima, 0, 0, 0, 0, 0, [],
            [.. disciplinas.Select(d => new DisciplinaCorrigida(d.Nome, 0, 0, 0, 0, 0, 0, 0, d.Nota))]));

    private static Resultado Criar(Correcao correcao)
        => new(1, 1, 1, 1, Guid.NewGuid(), 1, 1, correcao, new string('0', 64), DateTime.UtcNow);

    [Fact]
    public void Exemplo_F_so_corrigidos_entram_na_media()
    {
        var grupo = AgregadorDeResultados.Resumir(
            [Corrigido(8.00m), Corrigido(6.82m), Criar(Correcao.SemNota(SituacaoResultado.NaoCorrigido, "ausente")), null]);

        Assert.Equal(4, grupo.Participantes);
        Assert.Equal((2, 1, 1, 0, 0), (grupo.Corrigidos, grupo.NaoCorrigidos, grupo.SemCartao, grupo.Pendentes, grupo.Erros));
        Assert.Equal(7.41m, grupo.Media);
        Assert.Equal(6.82m, grupo.Menor);
        Assert.Equal(8.00m, grupo.Maior);
    }

    [Fact]
    public void Pendente_e_erro_sao_contados_a_parte_e_nao_entram_na_media()
    {
        var grupo = AgregadorDeResultados.Resumir(
        [
            Criar(Correcao.SemNota(SituacaoResultado.Pendente, null)),
            Criar(Correcao.SemNota(SituacaoResultado.Erro, "gabaritoDivergente")),
        ]);

        Assert.Equal((2, 0, 1, 1), (grupo.Participantes, grupo.Corrigidos, grupo.Pendentes, grupo.Erros));
        Assert.Null(grupo.Media);
        Assert.Null(grupo.Menor);
        Assert.Null(grupo.Maior);
        Assert.Equal([0, 0, 0, 0, 0], grupo.Distribuicao);
        Assert.Empty(grupo.Disciplinas);
    }

    [Theory]
    [InlineData(0, 10, 0)]
    [InlineData(1.99, 10, 0)]
    [InlineData(2.00, 10, 1)]
    [InlineData(3.99, 10, 1)]
    [InlineData(4.00, 10, 2)]
    [InlineData(6.00, 10, 3)]
    [InlineData(8.00, 10, 4)]
    [InlineData(10.00, 10, 4)]
    [InlineData(30, 50, 3)]
    [InlineData(0, 0, 0)]
    public void Distribui_pela_nota_sobre_a_maxima(double nota, double maxima, int faixa)
    {
        var grupo = AgregadorDeResultados.Resumir([Corrigido((decimal)nota, (decimal)maxima)]);

        var esperada = new int[5];
        esperada[faixa] = 1;
        Assert.Equal(esperada, grupo.Distribuicao);
    }

    [Fact]
    public void Media_por_disciplina_sobre_os_corrigidos_na_ordem_em_que_aparecem()
    {
        var grupo = AgregadorDeResultados.Resumir(
        [
            Corrigido(5, 10, ("LP", 7.27m), ("MA", 6m)),
            Corrigido(5, 10, ("LP", 6m), ("MA", 5.01m)),
        ]);

        Assert.Equal(
            [new MediaDeDisciplina("LP", 6.64m), new MediaDeDisciplina("MA", 5.51m)],
            grupo.Disciplinas);
    }

    [Theory]
    [InlineData(1, 3, 33.33)]
    [InlineData(2, 3, 66.67)]
    [InlineData(0, 3, 0)]
    [InlineData(3, 3, 100)]
    public void Percentual_de_acerto(int acertos, int total, double esperado)
        => Assert.Equal((decimal)esperado, AgregadorDeResultados.Percentual(acertos, total));

    [Fact]
    public void Sem_corrigidos_nao_ha_percentual()
        => Assert.Null(AgregadorDeResultados.Percentual(0, 0));
}
