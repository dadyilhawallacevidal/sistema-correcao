using Xunit;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Testes.Unidade.Avaliacoes;

public sealed class GabaritoTestes
{
    private static DadosDaQuestao Questao(int numero, char? gabarito = 'A', decimal? peso = null, bool anulada = false)
        => new(numero, gabarito, "Matemática", null, peso, anulada);

    [Theory]
    [InlineData("a", 4, 'A')]
    [InlineData("D", 4, 'D')]
    [InlineData("E", 4, null)]
    [InlineData("E", 5, 'E')]
    [InlineData("AB", 4, null)]
    [InlineData("", 4, null)]
    [InlineData(null, 4, null)]
    public void Letra_fora_da_faixa_nao_vale(string? texto, int alternativas, char? esperada)
        => Assert.Equal(esperada, RegrasGabarito.Letra(texto, alternativas));

    [Theory]
    [InlineData("0", true)]
    [InlineData("100", true)]
    [InlineData("2.125", true)]
    [InlineData("100.001", false)]
    [InlineData("-1", false)]
    [InlineData("1.0001", false)]
    public void Peso_de_zero_a_cem_com_ate_tres_casas(string peso, bool vale)
        => Assert.Equal(vale, RegrasGabarito.PesoValido(decimal.Parse(peso, System.Globalization.CultureInfo.InvariantCulture)));

    [Fact]
    public void Pesos_em_todas_ou_em_nenhuma()
    {
        Assert.True(RegrasGabarito.PesosCoerentes([null, null]));
        Assert.True(RegrasGabarito.PesosCoerentes([1m, 0m]));
        Assert.False(RegrasGabarito.PesosCoerentes([1m, null]));
    }

    [Fact]
    public void Gabarito_completo_so_com_todas_as_letras()
    {
        var prova = new Prova(1, 1);
        prova.Definir(5, 4, [Questao(1), Questao(2, gabarito: null)]);
        Assert.False(prova.GabaritoCompleto);

        prova.Definir(5, 4, [Questao(1), Questao(2, 'B')]);

        Assert.True(prova.GabaritoCompleto);
        Assert.Null(prova.PesoTotal);
        Assert.Equal(2, prova.QtdQuestoes);
    }

    [Fact]
    public void Peso_total_soma_as_questoes_inclusive_anuladas()
    {
        var prova = new Prova(1, 1);

        prova.Definir(5, 4, [Questao(1, peso: 2.5m), Questao(2, peso: 3m, anulada: true)]);

        Assert.Equal(5.5m, prova.PesoTotal);
    }

    [Fact]
    public void Substituir_o_gabarito_atualiza_no_lugar_e_remove_as_que_sobram()
    {
        var prova = new Prova(1, 1);
        prova.Definir(5, 4, [Questao(1), Questao(2), Questao(3)]);
        var primeira = prova.Questao(1);

        var trocou = prova.Definir(5, 4, [Questao(1, 'C'), Questao(2)]);

        Assert.False(trocou);
        Assert.Same(primeira, prova.Questao(1));
        Assert.Equal('C', prova.Questao(1)!.Gabarito);
        Assert.Equal([1, 2], prova.Questoes.Select(q => q.Numero).Order());
    }

    [Fact]
    public void Layout_fica_fixado_ate_trocar_o_template()
    {
        var prova = new Prova(1, 1);
        Assert.False(prova.Definir(5, 4, [Questao(1)]));
        prova.FixarLayout(9);
        prova.FixarLayout(10);
        Assert.Equal(9, prova.LayoutVersaoId);

        Assert.False(prova.Definir(5, 4, [Questao(1)]));
        Assert.Equal(9, prova.LayoutVersaoId);

        Assert.True(prova.Definir(6, 4, [Questao(1)]));
        Assert.Null(prova.LayoutVersaoId);
    }

    [Fact]
    public void Historico_registra_so_o_que_mudou_como_texto()
    {
        var antes = Questao(1, 'A', 2.5m);

        var mudancas = ProvaQuestaoHistorico.Comparar(antes, antes with { Gabarito = 'B', Anulada = true, Peso = 2.500m });

        Assert.Equal(
            [new(CampoDoGabarito.Gabarito, "A", "B"), new(CampoDoGabarito.Anulada, "Não", "Sim")],
            mudancas);
    }

    [Fact]
    public void Historico_de_peso_usa_ponto_e_sem_zeros_sobrando()
    {
        var antes = Questao(1, peso: 1.000m);

        var mudanca = Assert.Single(ProvaQuestaoHistorico.Comparar(antes, antes with { Peso = 2.5m }));

        Assert.Equal(("1", "2.5"), (mudanca.ValorAnterior, mudanca.ValorNovo));
    }

    [Fact]
    public void Conteudo_do_qr_segue_o_contrato()
        => Assert.Equal("1;34;3;12;7;2019004471", QrDoCartao.Montar(34, 3, 12, 7, "2019004471"));

    [Theory]
    [InlineData(true, SituacaoAluno.Ativo, true)]
    [InlineData(true, SituacaoAluno.Deficiente, true)]
    [InlineData(true, SituacaoAluno.Transferido, false)]
    [InlineData(true, SituacaoAluno.Abandono, false)]
    [InlineData(false, SituacaoAluno.Ativo, false)]
    public void Transferido_e_abandono_nao_recebem_cartao(bool ativo, SituacaoAluno situacao, bool recebe)
        => Assert.Equal(recebe, Elegibilidade.RecebeCartao(ativo, situacao));
}
