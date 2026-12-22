using Xunit;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Testes.Unidade.Templates;

public sealed class CalibracaoTestes
{
    [Fact]
    public void Tudo_nulo_e_valido()
        => Assert.Empty(RegrasCalibracao.Validar(ValoresCalibracao.Padroes));

    [Fact]
    public void Os_extremos_das_faixas_valem()
    {
        Assert.Empty(RegrasCalibracao.Validar(new(0.95m, 0.90m, 1.00m, 255, false)));
        Assert.Empty(RegrasCalibracao.Validar(new(0.30m, 0.10m, 0.50m, 0, true)));
    }

    [Fact]
    public void Fora_das_faixas_cada_campo_responde()
    {
        var erros = RegrasCalibracao.Validar(new(0.96m, 0.09m, 0.49m, 256, null));

        Assert.Equal(
            ["limiarDuvidoso", "limiarMarcada", "nivelTintaSolida", "razaoRasura"],
            erros.Keys.Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(null, 0.65)] // contra o limiar de marcada padrão
    [InlineData(0.40, null)] // contra o limiar duvidoso padrão (0,45)
    [InlineData(0.50, 0.50)]
    public void Duvidoso_precisa_ficar_abaixo_da_marcada(double? marcada, double? duvidoso)
        => Assert.Contains(
            "limiarDuvidoso",
            RegrasCalibracao.Validar(new((decimal?)marcada, (decimal?)duvidoso, null, null, null)).Keys);

    [Fact]
    public void Mais_de_tres_casas_decimais_e_recusado()
        => Assert.Contains("limiarMarcada", RegrasCalibracao.Validar(new(0.6501m, null, null, null, null)).Keys);
}

public sealed class PosicaoTestes
{
    private static readonly GeometriaDaPagina Geometria = new(
        new Area(0, 0, 2480, 3508), new Area(100, 100, 540, 540), [new Circulo(1000, 2000, 22)]);

    private static Posicao Nome(int x, int y, int largura, int altura, int? fonte = 11)
        => new(CampoDoCartao.Nome, new Area(x, y, largura, altura), fonte);

    [Fact]
    public void Os_padroes_sao_cinco_e_o_qr_acompanha_o_layout()
    {
        var padroes = RegrasPosicao.Padroes(new Area(10, 20, 30, 40));

        Assert.Equal(5, padroes.Count);
        Assert.Equal(new Area(10, 20, 30, 40), padroes[0].Area);
        Assert.Null(padroes[0].TamanhoFonte);
        Assert.Equal(new Area(700, 180, 1600, 70), padroes[1].Area);
        Assert.Equal(RegrasPosicao.QrPadrao, RegrasPosicao.Padroes(null)[0].Area);
    }

    [Fact]
    public void Completar_substitui_so_as_informadas()
    {
        var completas = RegrasPosicao.Completar([Nome(1, 2, 3, 4)], null);

        Assert.Equal(5, completas.Count);
        Assert.Equal(new Area(1, 2, 3, 4), completas[1].Area);
        Assert.Equal(new Area(700, 270, 700, 60), completas[2].Area);
    }

    [Theory]
    [InlineData(-1, 0, 10, 10, "Fora da página.")]
    [InlineData(2470, 0, 20, 10, "Fora da página.")]
    [InlineData(0, 3500, 10, 20, "Fora da página.")]
    [InlineData(990, 1990, 30, 30, "Sobre uma bolha do layout.")]
    public void Fora_da_pagina_ou_sobre_bolha(int x, int y, int largura, int altura, string mensagem)
    {
        var erros = RegrasPosicao.Validar([Nome(x, y, largura, altura)], Geometria);

        Assert.Equal(mensagem, erros["posicoes[0]"]);
    }

    [Fact]
    public void Encostar_na_bolha_sem_a_cobrir_vale()
        => Assert.Empty(RegrasPosicao.Validar([Nome(900, 2000, 78, 10)], Geometria));

    [Theory]
    [InlineData(5, false)]
    [InlineData(6, true)]
    [InlineData(24, true)]
    [InlineData(25, false)]
    public void Fonte_de_6_a_24(int fonte, bool vale)
        => Assert.Equal(vale, RegrasPosicao.Validar([Nome(700, 180, 100, 70, fonte)], Geometria).Count == 0);

    [Fact]
    public void Posicoes_omitidas_sao_conferidas_no_padrao()
    {
        // Bolha sob a posição padrão da matrícula.
        var geometria = Geometria with { Bolhas = [new Circulo(720, 290, 22)] };

        var erros = RegrasPosicao.ValidarConjunto([Nome(700, 180, 100, 70)], geometria);

        Assert.Equal(("posicoes.Matricula", "Posição padrão: Sobre uma bolha do layout."), (erros.Keys.Single(), erros.Values.Single()));
        Assert.Empty(RegrasPosicao.ValidarConjunto(
            [new Posicao(CampoDoCartao.Matricula, new Area(1500, 270, 100, 60), 11)], geometria));
    }

    [Fact]
    public void Qr_fora_da_regiao_do_layout_e_campo_repetido()
    {
        var qr = new Posicao(CampoDoCartao.Qr, new Area(100, 100, 600, 600), null);

        var erros = RegrasPosicao.Validar([Nome(700, 180, 100, 70), qr, Nome(700, 300, 100, 70)], Geometria);

        Assert.Equal("O QR deve ficar dentro da região do QR do layout.", erros["posicoes[1]"]);
        Assert.Equal("Campo repetido.", erros["posicoes[2]"]);
    }
}
