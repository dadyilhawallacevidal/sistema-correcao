using OpenCvSharp;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Research R9, passos 1 a 5: o que sobra do master depois do que o documento convertido imprime.</summary>
public sealed class SegmentadorDeMasterTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static MasterSegmentado Segmentar(MasterEnviadoSintetico master, DocumentoDesenho? convertido = null)
        => SegmentadorDeMaster.Segmentar(master.Png, convertido ?? master.Convertido, master.Geometria, Ct);

    private static bool Cobre(Area regiao, Area alvo, int folga = 6)
        => Math.Abs(regiao.X - alvo.X) <= folga && Math.Abs(regiao.Y - alvo.Y) <= folga
            && Math.Abs(regiao.Largura - alvo.Largura) <= 2 * folga && Math.Abs(regiao.Altura - alvo.Altura) <= 2 * folga;

    private static bool Cruza(Area a, Area b) => Caixa.Da(a).Sobrepoe(Caixa.Da(b));

    [Fact]
    public void Segmentar_DeveSepararRetangulosLinhasELogos()
    {
        using var segmentos = Segmentar(MasterEnviadoSintetico.Criar());

        Assert.Equal(2, segmentos.Retangulos.Count);
        Assert.All(MasterEnviadoSintetico.Retangulos, alvo =>
            Assert.Contains(segmentos.Retangulos, r => Cobre(r.Area, alvo) && r.Espessura is >= 3 and <= 6));
        Assert.Equal(3, segmentos.Linhas.Count);
        Assert.All(MasterEnviadoSintetico.Linhas, alvo => Assert.Contains(segmentos.Linhas, l => Cobre(l.Area, alvo)));
        Assert.Single(segmentos.Linhas, l => l.Orientacao == OrientacaoDaLinha.Vertical);
        Assert.All(MasterEnviadoSintetico.Logos, alvo => Assert.Contains(segmentos.Regioes, r => Cobre(r, alvo)));
        // Sobram as duas figuras e as dez linhas de texto, sem nada dos números, rótulos, bolhas ou QR.
        Assert.Equal(12, segmentos.Regioes.Count);
    }

    [Fact]
    public void Segmentar_NadaDoQueODocumentoImprimeDeveSobrar()
    {
        var master = MasterEnviadoSintetico.Criar(conteudo: false);

        using var segmentos = Segmentar(master);

        Assert.Empty(segmentos.Retangulos);
        Assert.Empty(segmentos.Linhas);
        Assert.Empty(segmentos.Regioes);
    }

    [Fact]
    public void Segmentar_ComNumeracaoERotulosDesligados_DeveRecuperarOQueEstaNoMaster()
    {
        var master = MasterEnviadoSintetico.Criar(conteudo: false);
        var semTextos = master.Convertido with
        {
            Elementos =
            [
                .. master.Convertido.Elementos.Select(e => e switch
                {
                    ElementoGradeDeQuestoes g => g with { Numeracao = false },
                    ElementoQuadroDeFlags q => q with { Itens = [.. q.Itens.Select(i => i with { Rotulo = string.Empty })] },
                    _ => e,
                }),
            ],
        };

        using var segmentos = Segmentar(master, semTextos);

        // Os números à esquerda da primeira coluna (x 400) e os rótulos à direita das flags (x 400, y de 900 a 1170).
        Assert.Contains(segmentos.Regioes, r => Cruza(r, new Area(287, 1570, 73, 870)));
        Assert.Contains(segmentos.Regioes, r => Cruza(r, new Area(439, 884, 200, 32)));
    }

    /// <summary>Visto em masters reais: restos de moldura se uniam numa caixa do tamanho da página.</summary>
    [Fact]
    public void Segmentar_CaixasQueSeCruzamEmCadeia_NaoViramUmaRegiaoDoTamanhoDaPagina()
    {
        using var imagem = Cv2.ImDecode(MasterEnviadoSintetico.Criar(conteudo: false).Png, ImreadModes.Color);
        // Seis traços inclinados em escada: a abertura morfológica não os vê como linha, e as caixas se sobrepõem.
        for (var i = 0; i < 6; i++)
        {
            var (x, y) = (1800 + (i % 2 * 100), 500 + (i * 250));
            Cv2.Line(imagem, new Point(x, y), new Point(x + 300, y + 300), Scalar.All(0), 6);
        }

        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(
            png, MasterEnviadoSintetico.Criar(conteudo: false).Convertido,
            MasterEnviadoSintetico.Criar(conteudo: false).Geometria, Ct);

        Assert.NotEmpty(segmentos.Regioes);
        Assert.All(segmentos.Regioes, r => Assert.InRange(r.Altura, 1, 600));
    }

    [Fact]
    public void Recortar_DeveSairDoMasterColorido()
    {
        using var segmentos = Segmentar(MasterEnviadoSintetico.Criar());
        var regiao = segmentos.Regioes.Single(r => Cobre(r, MasterEnviadoSintetico.Logos[1]));

        var caixa = segmentos.CaixaDoRecorte(regiao);
        var recorte = segmentos.Recortar(caixa);

        Assert.Equal((caixa.Largura, caixa.Altura), (recorte.Largura, recorte.Altura));
        using var imagem = Cv2.ImDecode(recorte.Conteudo, ImreadModes.Unchanged);
        var canto = imagem.At<Vec3b>(10, 10);
        Assert.Equal((0x10, 0x80, 0xF0), (canto.Item0, canto.Item1, canto.Item2));
    }

    [Fact]
    public void Segmentar_ImagemIlegivel_DeveLancar()
    {
        var master = MasterEnviadoSintetico.Criar(conteudo: false);

        Assert.Throws<InvalidDataException>(() => SegmentadorDeMaster.Segmentar(
            "não é imagem"u8.ToArray(), master.Convertido, master.Geometria, Ct));
    }
}
