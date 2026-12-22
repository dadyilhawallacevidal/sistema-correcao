using OmrEngine.Contracts;
using SistemaCorrecao.Leitura.Application.Factories;
using SistemaCorrecao.Leitura.Application.Helpers;
using SistemaCorrecao.Leitura.Application.Validators;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Templates.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

public sealed class LeituraApplicationTestes
{
    [Fact]
    public void Calibracao_vazia_mantem_os_padroes_do_motor()
    {
        var opcoes = CalibracaoHelper.ParaOpcoes(new CalibracaoRef(null, 0, null, null, null, null, null));

        Assert.Equal((0.65, 0.45, 0.85, 128, true), (opcoes.LimiarMarcada, opcoes.LimiarBranco, opcoes.RazaoRasura,
            opcoes.NivelTintaSolida, opcoes.DetectarMarcaForaDaBolha));
    }

    [Fact]
    public void Calibracao_gravada_substitui_os_padroes()
    {
        var opcoes = CalibracaoHelper.ParaOpcoes(new CalibracaoRef(1, 1, 0.7m, 0.5m, 0.9m, 100, false));

        Assert.Equal((0.7, 0.5, 0.9, 100, false), (opcoes.LimiarMarcada, opcoes.LimiarBranco, opcoes.RazaoRasura,
            opcoes.NivelTintaSolida, opcoes.DetectarMarcaForaDaBolha));
    }

    [Fact]
    public void A_fabrica_guarda_so_as_marcas_validas_da_questao_e_o_codigo_como_questao_zero()
    {
        var questao = new LeituraQuestao(
            1,
            [new LeituraMarca('A', 0.9, true, Rasura: true), new LeituraMarca('B', 0.95, true)],
            ClassificacaoQuestao.Unica);
        var codigo = new LeituraQuestao(0, [new LeituraMarca('C', 0.8, true)], ClassificacaoQuestao.Unica);
        var lida = new LeituraCartao(
            null, [questao], new Dictionary<string, bool> { ["ausente"] = false }, 1, ["aviso"], CodigoDeficiencia: codigo);

        var completa = LeituraFactory.Create(new LeituraOmr(1, 2, 1), lida);

        Assert.Equal((ClassificacaoLida.Unica, "B"), (completa.Questoes[0].Classificacao, completa.Questoes[0].Letras));
        Assert.Equal([1, 1, 0], completa.Marcas.Select(m => m.Numero));
        Assert.Equal("ausente", Assert.Single(completa.Flags).Nome);
        Assert.Equal("aviso", Assert.Single(completa.Avisos).Texto);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0.12345, 0.123)]
    [InlineData(7, 1)]
    [InlineData(double.NaN, 0)]
    public void Fracoes_ficam_entre_0_e_1(double valor, double esperado)
        => Assert.Equal((decimal)esperado, LeituraFactory.Fracao(valor));

    [Fact]
    public void O_recorte_envolve_as_bolhas_com_a_margem_sem_sair_da_imagem()
    {
        var regiao = GeometriaHelper.Envolver([new BolhaLayout('A', 100, 50, 10), new BolhaLayout('B', 140, 50, 10)], 2);
        var naBorda = GeometriaHelper.Envolver([new BolhaLayout('A', 5, 5, 10)], 2);

        Assert.Equal(new Regiao(70, 20, 100, 60), regiao);
        Assert.Equal(new Regiao(0, 0, 35, 35), naBorda);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("ab", false)]
    [InlineData("  a  ", false)]
    [InlineData("Página ilegível.", true)]
    public void Descarte_exige_motivo_de_3_a_500_caracteres(string? motivo, bool valido)
        => Assert.Equal(valido, new DescartarRequestValidator().Validate(new DescartarRequest(motivo, 1)).IsValid);
}
