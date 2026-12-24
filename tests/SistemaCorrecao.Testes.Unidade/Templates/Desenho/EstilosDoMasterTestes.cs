using SistemaCorrecao.Comum.Fontes;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;
using SkiaSharp;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>A aparência da grade lida no master enviado (hotfix 0.4.1).</summary>
public sealed class EstilosDoMasterTestes
{
    private const string Azul = "#1f4e9c";

    private static IReadOnlyDictionary<string, EstiloRecuperado> Estilos(MasterEnviadoSintetico master)
    {
        using var segmentado = SegmentadorDeMaster.Segmentar(
            master.Png, master.Convertido, master.Geometria, TestContext.Current.CancellationToken);
        return segmentado.Estilos;
    }

    private static EstiloRecuperado DaGrade(MasterEnviadoSintetico master)
        => Estilos(master)[master.Convertido.Elementos.OfType<ElementoGradeDeQuestoes>().Single().Id];

    [Fact]
    public void Ler_CartaoPretoSimples_DeveFicarNosPadroes()
    {
        var master = MasterEnviadoSintetico.Criar();

        Assert.All(Estilos(master).Values, e => Assert.Equal(new EstiloRecuperado(CorDoDesenho.Preto), e));
    }

    [Fact]
    public void Ler_BolhasAzuisComLetraEFaixaCinza_DeveRecuperarOsTresCampos()
    {
        var grade = DesenhosDeTeste.Grade() with
        {
            CorBolha = Azul,
            LetraNaBolha = true,
            FundoNumeracao = FundoDaNumeracao.Cinza,
            CorNumeracao = "#b01020",
        };
        var flags = DesenhosDeTeste.Flags() with { CorBolha = Azul };

        var master = MasterEnviadoSintetico.Criar(
            conteudo: false, elementos: [DesenhosDeTeste.Qr(), grade, flags]);

        var estilo = DaGrade(master);
        Assert.True(estilo.LetraNaBolha);
        Assert.True(estilo.FundoCinza);
        Parecida(Azul, estilo.CorBolha);
        Parecida("#b01020", estilo.CorNumeracao);
        var quadro = master.Convertido.Elementos.OfType<ElementoQuadroDeFlags>().Single();
        Parecida(Azul, Estilos(master)[quadro.Id].CorBolha);
    }

    /// <summary>Como num cartão de gráfica: um retângulo cinza por número, mais longe da bolha, e letra preta.</summary>
    [Fact]
    public void Ler_CartaoDeGraficaComRetanguloPorNumero_DeveAcharOFundo()
    {
        var grade = DesenhosDeTeste.Grade() with { Numeracao = false };
        var master = MasterEnviadoSintetico.Criar(
            tela =>
            {
                using var cinza = new SKPaint { Color = new SKColor(0xBB, 0xBB, 0xBB) };
                using var vermelho = new SKPaint { Color = new SKColor(0xC0, 0x10, 0x10), IsAntialias = true };
                using var fonte = new SKFont(FontesDejaVu.Obter(negrito: false), 30);
                foreach (var bolha in GeometriaDoDesenho.BolhasDaGrade(grade).Where(b => b.Alternativa == 0))
                {
                    tela.DrawRect(bolha.X - 120, bolha.Y - 30, 80, 60, cinza);
                    tela.DrawText(
                        $"{bolha.Numero:00}", bolha.X - 100, bolha.Y + 11, SKTextAlign.Left, fonte, vermelho);
                }
            },
            conteudo: false, elementos: [DesenhosDeTeste.Qr(), grade]);

        var estilo = DaGrade(master);

        Assert.True(estilo.FundoCinza);
        Assert.False(estilo.LetraNaBolha);
        Parecida("#c01010", estilo.CorNumeracao);
        Assert.Equal(CorDoDesenho.Preto, estilo.CorBolha);
    }

    private static void Parecida(string esperada, string lida)
    {
        var (a, b) = (CorDoDesenho.Canais(esperada), CorDoDesenho.Canais(lida));
        Assert.True(
            Math.Abs(a.R - b.R) <= 40 && Math.Abs(a.G - b.G) <= 40 && Math.Abs(a.B - b.B) <= 40,
            $"esperada {esperada}, lida {lida}");
    }
}
