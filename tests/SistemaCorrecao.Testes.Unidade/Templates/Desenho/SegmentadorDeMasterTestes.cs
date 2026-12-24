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
        // O teto da união (400 px), mais nada: um traço sozinho tem 300 px.
        Assert.All(segmentos.Regioes, r => Assert.InRange(r.Altura, 1, 400));
    }

    [Theory]
    [InlineData(1.3)]
    [InlineData(2.2)]
    public void Segmentar_NumeracaoDoMasterEnviado_NaoDeveSobrar(double passos)
    {
        // O número original fica a "passos" da primeira bolha, numa faixa cinza um pouco mais alta que a coluna.
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        var grade = origem.Convertido.Elementos.OfType<ElementoGradeDeQuestoes>().Single();
        var centro = grade.X - (int)(passos * grade.PassoAlternativa);
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        var altura = (grade.QuestoesPorColuna - 1) * grade.PassoQuestao;
        Cv2.Rectangle(imagem, new Rect(centro - 20, grade.Y - 45, 40, altura + 90), new Scalar(180, 180, 180), -1);
        for (var linha = 0; linha < grade.QuestoesPorColuna; linha++)
        {
            Cv2.PutText(
                imagem, $"{linha + 1}", new Point(centro - 16, grade.Y + (linha * grade.PassoQuestao) + 10),
                HersheyFonts.HersheySimplex, 0.9, Scalar.All(0), 2);
        }

        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        Assert.Empty(segmentos.Regioes);
        Assert.Empty(segmentos.Linhas);
        Assert.Empty(segmentos.Retangulos);
    }

    /// <summary>A moldura em volta da grade fica dentro da largura da máscara da numeração.</summary>
    [Fact]
    public void Segmentar_MolduraRenteAGrade_DeveContinuarUmRetangulo()
    {
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        var grade = origem.Convertido.Elementos.OfType<ElementoGradeDeQuestoes>().Single();
        var moldura = new Rect(
            grade.X - 200, grade.Y - 120, 900, (grade.QuestoesPorColuna * grade.PassoQuestao) + 200);
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        Cv2.Rectangle(imagem, moldura, Scalar.All(0), 4);
        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        var retangulo = Assert.Single(segmentos.Retangulos);
        Assert.True(
            Cobre(retangulo.Area, new Area(moldura.X, moldura.Y, moldura.Width, moldura.Height)),
            retangulo.Area.ToString());
    }

    /// <summary>Na faixa da numeração só sai o que tem tamanho de número.</summary>
    [Fact]
    public void Segmentar_NaFaixaDaNumeracao_LinhasFigurasETextosMaioresDevemFicar()
    {
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        var grade = origem.Convertido.Elementos.OfType<ElementoGradeDeQuestoes>().Single();
        var x = grade.X - (2 * grade.PassoAlternativa);
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        // Um número solto, que sai.
        Cv2.PutText(imagem, "12", new Point(x + 90, grade.Y + 10), HersheyFonts.HersheySimplex, 0.9, Scalar.All(0), 2);
        // O que fica: linha que atravessa a faixa, traço vertical, figura e texto grande.
        var linha = new Rect(x - 150, grade.Y + 150, 250, 4);
        var traco = new Rect(x + 40, grade.Y + 250, 4, 200);
        var figura = new Rect(x, grade.Y + 500, 70, 70);
        Cv2.Rectangle(imagem, linha, Scalar.All(0), -1);
        Cv2.Rectangle(imagem, traco, Scalar.All(0), -1);
        Cv2.Circle(imagem, new Point(figura.X + 35, figura.Y + 35), 35, Scalar.All(0), -1);
        Cv2.PutText(imagem, "AB", new Point(x, grade.Y + 700), HersheyFonts.HersheySimplex, 2.5, Scalar.All(0), 6);
        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        Assert.Equal(2, segmentos.Linhas.Count);
        Assert.Contains(segmentos.Linhas, l => Cobre(l.Area, new Area(linha.X, linha.Y, linha.Width, linha.Height)));
        Assert.Contains(segmentos.Linhas, l => Cobre(l.Area, new Area(traco.X, traco.Y, traco.Width, traco.Height)));
        Assert.Equal(2, segmentos.Regioes.Count);
        Assert.Contains(segmentos.Regioes, r => Cruza(r, new Area(figura.X, figura.Y, figura.Width, figura.Height)));
        Assert.Contains(segmentos.Regioes, r => Cruza(r, new Area(x, grade.Y + 645, 60, 50)));
    }

    /// <summary>Visto em masters reais: a faixa cinza dos números encosta nas linhas da tabela.</summary>
    [Fact]
    public void Segmentar_FaixaDosNumerosEncostadaNumaLinha_DeveSairSoAFaixa()
    {
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        var grade = origem.Convertido.Elementos.OfType<ElementoGradeDeQuestoes>().Single();
        var x = grade.X - (2 * grade.PassoAlternativa);
        var altura = grade.QuestoesPorColuna * grade.PassoQuestao;
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        Cv2.Rectangle(imagem, new Rect(x, grade.Y - 40, 70, altura), new Scalar(179, 179, 179), -1);
        var linha = new Rect(x - 6, grade.Y - 40, 6, altura);
        Cv2.Rectangle(imagem, linha, Scalar.All(0), -1);
        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        Assert.Empty(segmentos.Regioes);
        var achada = Assert.Single(segmentos.Linhas);
        Assert.True(Cobre(achada.Area, new Area(linha.X, linha.Y, linha.Width, linha.Height)), achada.ToString());
    }

    [Fact]
    public void Segmentar_FaixaCinzaComSerrilhado_NaoViraRiscos()
    {
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        // O cinza dos cartões reais, oscilando em torno de 180 como depois do redimensionamento.
        for (var x = 1600; x < 2200; x++)
        {
            Cv2.Line(imagem, new Point(x, 600), new Point(x, 679), Scalar.All(178 + (x % 5)), 1);
        }

        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        Assert.Empty(segmentos.Linhas);
        Assert.Single(segmentos.Regioes);
    }

    [Fact]
    public void Segmentar_FaixaPreenchidaComTexto_DeveSerUmBlocoSemLinhas()
    {
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        var faixa = new Rect(1500, 600, 800, 130);
        Cv2.Rectangle(imagem, faixa, new Scalar(179, 179, 179), -1);
        Cv2.PutText(imagem, "PARA USO DO APLICADOR", new Point(1530, 680), HersheyFonts.HersheySimplex, 1.5, Scalar.All(0), 3);
        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        Assert.Empty(segmentos.Linhas);
        var bloco = Assert.Single(segmentos.Regioes);
        Assert.True(Cobre(bloco, new Area(faixa.X, faixa.Y, faixa.Width, faixa.Height)), bloco.ToString());
        Assert.Contains(bloco, segmentos.Blocos);
    }

    /// <summary>Visto em masters reais: o rótulo comprido e a linha cinza passam muito do nosso rótulo.</summary>
    [Fact]
    public void Segmentar_RotuloEmLinhaCinzaMaisCompridaQueONosso_NaoDeveSobrar()
    {
        var origem = MasterEnviadoSintetico.Criar(conteudo: false);
        var quadro = origem.Convertido.Elementos.OfType<ElementoQuadroDeFlags>().Single();
        var fim = quadro.X + (quadro.LarguraRotulo * 3 / 2);
        using var imagem = Cv2.ImDecode(origem.Png, ImreadModes.Color);
        Cv2.Rectangle(imagem, new Rect(quadro.X + 80, quadro.Y - 28, fim - quadro.X - 80, 56), new Scalar(179, 179, 179), -1);
        Cv2.PutText(imagem, "Estudante presente", new Point(quadro.X + 90, quadro.Y + 12), HersheyFonts.HersheySimplex, 1.1, Scalar.All(0), 2);
        Cv2.ImEncode(".png", imagem, out var png);

        using var segmentos = SegmentadorDeMaster.Segmentar(png, origem.Convertido, origem.Geometria, Ct);

        Assert.Empty(segmentos.Regioes);
        Assert.Empty(segmentos.Linhas);
        var rotulo = segmentos.Rotulos[quadro.Itens[0].Nome];
        Assert.InRange(rotulo.Direita, fim - 2, fim + 2);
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
