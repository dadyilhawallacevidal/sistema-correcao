using OpenCvSharp;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;

/// <summary>Um retângulo não preenchido do master: a caixa externa e a espessura do traço.</summary>
public sealed record RetanguloDoMaster(Area Area, int Espessura);

public sealed record LinhaDoMaster(Area Area, OrientacaoDaLinha Orientacao);

/// <summary>O que o master tem além do que o documento convertido vai imprimir, e o recorte colorido dele.</summary>
public sealed class MasterSegmentado : IDisposable
{
    private const int Folga = 2;
    private const double LimiarDeLeitura = 140;

    private readonly Mat _colorido;

    internal MasterSegmentado(
        Mat colorido, IReadOnlyList<RetanguloDoMaster> retangulos, IReadOnlyList<LinhaDoMaster> linhas,
        IReadOnlyList<Area> regioes, IReadOnlySet<Area> blocos,
        IReadOnlyDictionary<string, Area> rotulos, IReadOnlyDictionary<string, EstiloRecuperado> estilos)
    {
        Estilos = estilos;
        Blocos = blocos;
        Rotulos = rotulos;
        _colorido = colorido;
        Retangulos = retangulos;
        Linhas = linhas;
        Regioes = regioes;
    }

    public IReadOnlyList<RetanguloDoMaster> Retangulos { get; }

    public IReadOnlyList<LinhaDoMaster> Linhas { get; }

    /// <summary>Caixas justas do restante (textos e figuras), de cima para baixo.</summary>
    public IReadOnlyList<Area> Regioes { get; }

    /// <summary>As regiões que são blocos preenchidos (faixas, figuras maciças): valem como imagem, sem OCR.</summary>
    public IReadOnlySet<Area> Blocos { get; }

    /// <summary>Onde está o rótulo de cada flag no master, pelo nome dela; já saiu do que será segmentado.</summary>
    public IReadOnlyDictionary<string, Area> Rotulos { get; }

    /// <summary>A aparência de cada grade, quadro e código, pelo id do elemento (<see cref="EstilosDoMaster"/>).</summary>
    public IReadOnlyDictionary<string, EstiloRecuperado> Estilos { get; }

    public int Largura => _colorido.Width;

    public int Altura => _colorido.Height;

    /// <summary>A caixa de um recorte: a região com uma pequena folga, dentro da página.</summary>
    public Area CaixaDoRecorte(Area regiao)
    {
        var (x, y) = (Math.Max(0, regiao.X - Folga), Math.Max(0, regiao.Y - Folga));
        return new Area(
            x, y,
            Math.Min(Largura, regiao.X + regiao.Largura + Folga) - x,
            Math.Min(Altura, regiao.Y + regiao.Altura + Folga) - y);
    }

    /// <summary>O recorte do master colorido, em PNG, com o maior lado limitado ao das imagens do template.</summary>
    public ImagemDoDesenho Recortar(Area caixa)
    {
        using var recorte = new Mat(_colorido, new Rect(caixa.X, caixa.Y, caixa.Largura, caixa.Altura));
        var maior = Math.Max(caixa.Largura, caixa.Altura);
        if (maior <= RegrasTemplate.LarguraNormalizada)
        {
            return Png(recorte);
        }

        var escala = (double)RegrasTemplate.LarguraNormalizada / maior;
        using var menor = new Mat();
        Cv2.Resize(
            recorte, menor,
            new Size(Math.Max(1, (int)(caixa.Largura * escala)), Math.Max(1, (int)(caixa.Altura * escala))),
            0, 0, InterpolationFlags.Area);
        return Png(menor);
    }

    /// <summary>O recorte em preto e branco: sobre a faixa cinza, o OCR não lê o texto do recorte colorido.</summary>
    public ImagemDoDesenho RecortarParaLeitura(Area caixa)
    {
        using var recorte = new Mat(_colorido, new Rect(caixa.X, caixa.Y, caixa.Largura, caixa.Altura));
        using var cinza = new Mat();
        Cv2.CvtColor(recorte, cinza, ColorConversionCodes.BGR2GRAY);
        // Limiar fixo: com branco, cinza e preto no recorte, o de Otsu separa o branco do resto e apaga o texto.
        Cv2.Threshold(cinza, cinza, LimiarDeLeitura, 255, ThresholdTypes.Binary);
        return Png(cinza);
    }

    public void Dispose() => _colorido.Dispose();

    private static ImagemDoDesenho Png(Mat imagem)
    {
        Cv2.ImEncode(".png", imagem, out var png);
        return new ImagemDoDesenho(png, imagem.Width, imagem.Height);
    }
}

/// <summary>
/// Separa o master enviado em retângulos, linhas e regiões (research R9, passos 1 a 5): segmenta em cinza e guarda o
/// colorido para os recortes. Só é apagado antes o que o documento convertido imprime.
/// </summary>
public static class SegmentadorDeMaster
{
    private const int LadoMinimoDoRetangulo = 40;
    private const int TracoMaximo = 40;
    private const int TracoMaximoDeMoldura = 16;
    private const int ComprimentoDaAbertura = 101;
    private const int RazaoDaLinha = 20;
    private const int LarguraDaDilatacao = 45;
    private const int AlturaDaDilatacao = 5;
    private const int LadoDoRuido = 12;
    private const int LarguraMinimaDoBloco = 100;
    private const double TintaMinimaDoBloco = 0.6;
    private const double TomMinimoDoBloco = 110;
    private const int VaoMaximoDoRotulo = 16;

    /// <summary>
    /// Até onde a união de caixas pode crescer em altura. Sem o teto, restos de moldura espalhados se unem em cadeia
    /// numa caixa do tamanho da página, que encosta nas bolhas e é descartada com todo o texto que engoliu.
    /// </summary>
    private const int AlturaMaximaDaUniao = 400;

    /// <summary>
    /// Limites do limiar de Otsu: numa página quase toda branca ele pode cair no serrilhado (perdendo tinta clara) ou
    /// no papel. O piso fica acima do cinza das faixas preenchidas dos cartões (cerca de 180): encostado nele, a
    /// faixa se desfaz em centenas de riscos.
    /// </summary>
    private const double LimiarMinimo = 190;
    private const double LimiarMaximo = 225;

    /// <summary>Acima disto, um scan sujo: as manchas minúsculas saem antes de juntar as regiões.</summary>
    private const int ComponentesDeUmScanSujo = 3000;

    /// <param name="master">PNG (ou JPEG) colorido do master normalizado.</param>
    /// <exception cref="InvalidDataException">A imagem não é legível.</exception>
    public static MasterSegmentado Segmentar(
        byte[] master, DocumentoDesenho documentoConvertido, GeometriaGerada geometria, CancellationToken ct)
    {
        var colorido = Cv2.ImDecode(master, ImreadModes.Color);
        try
        {
            if (colorido.Empty())
            {
                throw new InvalidDataException("O master não é uma imagem legível.");
            }

            using var cinza = new Mat();
            Cv2.CvtColor(colorido, cinza, ColorConversionCodes.BGR2GRAY);
            var estilos = EstilosDoMaster.Ler(colorido, cinza, documentoConvertido, geometria, ct);
            var rotulos = Mascarar(cinza, documentoConvertido, geometria, ct);
            ct.ThrowIfCancellationRequested();

            using var tinta = Binarizar(cinza);
            var retangulos = Retangulos(tinta, ct);
            // Antes das linhas: a abertura fatiaria um bloco preenchido em dezenas de riscos.
            var blocos = Blocos(tinta, ct);
            var linhas = Linhas(tinta, ct);
            List<Area> regioes = [.. Regioes(tinta, ct), .. blocos];
            return new MasterSegmentado(
                colorido, retangulos, linhas, [.. regioes.OrderBy(r => r.Y).ThenBy(r => r.X)], blocos.ToHashSet(),
                rotulos, estilos);
        }
        catch
        {
            colorido.Dispose();
            throw;
        }
    }

    private static Dictionary<string, Area> Mascarar(
        Mat cinza, DocumentoDesenho documento, GeometriaGerada geometria, CancellationToken ct)
    {
        var raio = (double)documento.Bolha.Raio;
        Dictionary<string, Area> rotulos = [];
        foreach (var bolha in geometria.Circulos())
        {
            Cv2.Circle(
                cinza, new Point((int)Math.Round(bolha.X), (int)Math.Round(bolha.Y)),
                (int)Math.Ceiling(ValidadorDeDesenho.FolgaAteATinta * Math.Max(bolha.Raio, raio)), Scalar.All(255), -1);
        }

        Apagar(cinza, Caixa.Da(geometria.Qr), folga: 0);
        foreach (var elemento in documento.Elementos)
        {
            switch (elemento)
            {
                case ElementoGradeDeQuestoes grade:
                    MascararGrade(cinza, grade, raio, ct);
                    break;
                case ElementoQuadroDeFlags quadro:
                    foreach (var bolha in GeometriaDoDesenho.BolhasDoQuadro(quadro)
                        .Where(b => !string.IsNullOrWhiteSpace(b.Item.Rotulo)))
                    {
                        if (FaixaDoRotulo(cinza, bolha.X, bolha.Y, raio, quadro) is { } faixa)
                        {
                            Apagar(cinza, Caixa.Da(faixa), folga: 0);
                            rotulos[bolha.Item.Nome] = faixa;
                        }
                    }

                    break;
            }
        }

        return rotulos;
    }

    /// <summary>
    /// O rótulo de uma flag num master enviado: da bolha para a direita, enquanto houver tinta sem um vão maior que o
    /// de uma palavra. Alcança o rótulo comprido e o fim da linha cinza em que ele está. A altura é o passo do quadro,
    /// limitada para um quadro espaçado não levar o que está em volta.
    /// </summary>
    private static Area? FaixaDoRotulo(Mat cinza, double cx, double cy, double raio, ElementoQuadroDeFlags quadro)
    {
        var altura = Math.Min(Math.Abs(quadro.PassoY), 4 * raio);
        // Depois do disco apagado em volta da bolha.
        var x = (int)Math.Ceiling(cx + (ValidadorDeDesenho.FolgaAteATinta * raio));
        var y = Math.Max(0, (int)(cy - (altura / 2)));
        var baixo = Math.Min(cinza.Height, (int)(cy + (altura / 2)));
        var limite = Math.Min(cinza.Width, (int)(cx + (1.7 * raio) + (2 * quadro.LarguraRotulo)));
        // A tinta se mede só na altura do texto: a borda de uma moldura que cruza a faixa levaria a busca até o fim.
        var (topoDoTexto, baseDoTexto) = (Math.Max(0, (int)(cy - raio)), Math.Min(cinza.Height, (int)(cy + raio)));
        var fim = 0;
        for (var coluna = x; coluna < limite && baseDoTexto > topoDoTexto; coluna++)
        {
            if (fim > 0 ? coluna - fim > VaoMaximoDoRotulo : coluna - x > 4 * raio)
            {
                break;
            }

            using var faixa = new Mat(cinza, new Rect(coluna, topoDoTexto, 1, baseDoTexto - topoDoTexto));
            Cv2.MinMaxLoc(faixa, out double minimo, out _);
            if (minimo < LimiarMaximo)
            {
                fim = coluna + 1;
            }
        }

        return fim > 0 ? new Area(x, y, fim - x, baixo - y) : null;
    }

    /// <summary>A faixa dos números à esquerda de cada coluna e a das letras acima dela, quando o desenho as imprime.</summary>
    private static void MascararGrade(Mat cinza, ElementoGradeDeQuestoes grade, double raio, CancellationToken ct)
    {
        foreach (var coluna in GeometriaDoDesenho.BolhasDaGrade(grade).GroupBy(b => b.Coluna))
        {
            var (esquerda, direita) = (coluna.Min(b => b.X), coluna.Max(b => b.X));
            var (primeira, ultima) = (coluna.Min(b => b.Y), coluna.Max(b => b.Y));
            if (grade.Numeracao)
            {
                // Nos masters enviados o número fica mais longe que o nosso, muitas vezes numa faixa cinza que passa
                // da primeira e da última linha.
                var largura = Math.Max(2.5 * grade.PassoAlternativa, 9 * raio);
                var sobra = Math.Max(raio, 0.75 * grade.PassoQuestao);
                ApagarNumeracao(
                    cinza, new Caixa(esquerda - largura, primeira - sobra, largura, ultima - primeira + (2 * sobra)),
                    raio, ct);
            }

            if (grade.CabecalhoDeLetras)
            {
                var topo = Math.Min(
                    CaixasDeTinta.LetraDoCabecalho(esquerda, primeira, raio).Y, primeira - grade.PassoQuestao);
                Apagar(cinza, new Caixa(esquerda - raio, topo, direita - esquerda + (2 * raio), primeira - topo), 4);
            }
        }
    }

    /// <summary>
    /// Apaga da faixa só o que é numeração: o bloco cinza estreito em que os números vêm e componentes do tamanho de
    /// um número. Linhas, molduras, figuras e textos maiores ficam.
    /// </summary>
    private static void ApagarNumeracao(Mat cinza, Caixa faixa, double raio, CancellationToken ct)
    {
        // Um número impresso tem cerca de um raio e meio de altura, e quatro dígitos, quatro raios e pouco de largura.
        var (alturaMaxima, larguraMaxima) = (1.8 * raio, 5 * raio);
        bool NaFaixa(Rect c) => c.X >= faixa.X && c.Right <= faixa.Direita + 2 && c.Width <= larguraMaxima
            && c.Y + (c.Height / 2.0) >= faixa.Y && c.Y + (c.Height / 2.0) <= faixa.Base;

        // O bloco sai pelo tom, à parte do preto: encostado numa moldura, ele e ela seriam um componente só.
        using var tons = TonsDeBloco(cinza);
        foreach (var c in Componentes(tons, ct).Where(NaFaixa))
        {
            Apagar(cinza, new Caixa(c.X, c.Y, c.Width, c.Height), 3);
        }

        using var tinta = Binarizar(cinza);
        foreach (var c in Componentes(tinta, ct).Where(c => c.Height <= alturaMaxima && NaFaixa(c)))
        {
            Apagar(cinza, new Caixa(c.X, c.Y, c.Width, c.Height), 2);
        }
    }

    /// <summary>Só o tom dos blocos cinza, sem o que for fino (traços, serrilhado): 255 = bloco.</summary>
    internal static Mat TonsDeBloco(Mat cinza)
    {
        var tons = new Mat();
        Cv2.InRange(cinza, new Scalar(TomMinimoDoBloco), new Scalar(LimiarMaximo), tons);
        using var nucleo = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(LadoDoRuido, LadoDoRuido));
        Cv2.MorphologyEx(tons, tons, MorphTypes.Open, nucleo);
        return tons;
    }

    private static void Apagar(Mat imagem, Caixa caixa, int folga)
    {
        var x = Math.Max(0, (int)Math.Floor(caixa.X) - folga);
        var y = Math.Max(0, (int)Math.Floor(caixa.Y) - folga);
        var direita = Math.Min(imagem.Width, (int)Math.Ceiling(caixa.Direita) + folga);
        var baixo = Math.Min(imagem.Height, (int)Math.Ceiling(caixa.Base) + folga);
        if (direita > x && baixo > y)
        {
            Cv2.Rectangle(imagem, new Rect(x, y, direita - x, baixo - y), Scalar.All(255), -1);
        }
    }

    /// <summary>Tinta = 255, papel = 0.</summary>
    private static Mat Binarizar(Mat cinza)
    {
        var tinta = new Mat();
        var otsu = Cv2.Threshold(cinza, tinta, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
        Cv2.Threshold(cinza, tinta, Math.Clamp(otsu, LimiarMinimo, LimiarMaximo), 255, ThresholdTypes.BinaryInv);
        return tinta;
    }

    /// <summary>Contornos externos de quatro vértices com as quatro bordas pintadas; só a borda sai da tinta.</summary>
    private static List<RetanguloDoMaster> Retangulos(Mat tinta, CancellationToken ct)
    {
        Cv2.FindContours(
            tinta, out Point[][] contornos, out var hierarquia, RetrievalModes.CComp,
            ContourApproximationModes.ApproxSimple);

        List<RetanguloDoMaster> achados = [];
        for (var i = 0; i < contornos.Length; i++)
        {
            ct.ThrowIfCancellationRequested();
            // No modo CComp, sem pai = borda externa de um traço (o buraco é o filho).
            if (hierarquia[i].Parent >= 0)
            {
                continue;
            }

            var caixa = Cv2.BoundingRect(contornos[i]);
            if (caixa.Width < LadoMinimoDoRetangulo || caixa.Height < LadoMinimoDoRetangulo)
            {
                continue;
            }

            var vertices = Cv2.ApproxPolyDP(contornos[i], 0.01 * Cv2.ArcLength(contornos[i], true), true);
            if (vertices.Length != 4 || Cv2.ContourArea(vertices) < 0.95 * caixa.Width * caixa.Height
                || Traco(tinta, caixa) is not { } traco)
            {
                continue;
            }

            achados.Add(new RetanguloDoMaster(new Area(caixa.X, caixa.Y, caixa.Width, caixa.Height), traco));
        }

        foreach (var (area, espessura) in achados)
        {
            var traco = espessura + 2;
            foreach (var faixa in CaixasDeTinta.Contorno(
                new Area(area.X - 1, area.Y - 1, area.Largura + 2, area.Altura + 2), traco))
            {
                Pintar(tinta, faixa);
            }
        }

        return [.. achados.OrderBy(r => r.Area.Y).ThenBy(r => r.Area.X)];
    }

    /// <summary>
    /// A espessura do traço (mediana das medidas a um quarto, na metade e a três quartos de cada lado); nulo quando
    /// algum lado não é uma faixa de tinta ou a figura é cheia.
    /// </summary>
    private static int? Traco(Mat tinta, Rect caixa)
    {
        List<int> medidas = [];
        foreach (var fracao in new[] { 0.25, 0.5, 0.75 })
        {
            var x = caixa.X + (int)(caixa.Width * fracao);
            var y = caixa.Y + (int)(caixa.Height * fracao);
            medidas.Add(Corrida(tinta, x, caixa.Y, 0, 1));
            medidas.Add(Corrida(tinta, x, caixa.Bottom - 1, 0, -1));
            medidas.Add(Corrida(tinta, caixa.X, y, 1, 0));
            medidas.Add(Corrida(tinta, caixa.Right - 1, y, -1, 0));
        }

        if (medidas.Count(m => m > 0) < 11)
        {
            return null;
        }

        var mediana = medidas.Order().ElementAt(medidas.Count / 2);
        return mediana is > 0 and <= TracoMaximo && 2 * mediana < Math.Min(caixa.Width, caixa.Height) ? mediana : null;
    }

    /// <summary>Pixels de tinta seguidos a partir da borda (tolera um pixel de serrilhado nela).</summary>
    private static int Corrida(Mat tinta, int x, int y, int dx, int dy)
    {
        if (tinta.At<byte>(y, x) == 0)
        {
            (x, y) = (x + dx, y + dy);
        }

        var (largura, altura) = (tinta.Width, tinta.Height);
        var total = 0;
        while (total <= TracoMaximo && x >= 0 && y >= 0 && x < largura && y < altura
            && tinta.At<byte>(y, x) != 0)
        {
            total++;
            (x, y) = (x + dx, y + dy);
        }

        return total;
    }

    /// <summary>
    /// Áreas cheias mais grossas que um traço, com o que houver escrito dentro; saem da tinta para não virar também
    /// linhas e texto.
    /// </summary>
    private static List<Area> Blocos(Mat tinta, CancellationToken ct)
    {
        using var fechar = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(15, 15));
        using var abrir = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(TracoMaximo + 1, TracoMaximo + 1));
        using var cheias = new Mat();
        Cv2.MorphologyEx(tinta, cheias, MorphTypes.Close, fechar);
        Cv2.MorphologyEx(cheias, cheias, MorphTypes.Open, abrir);

        List<Area> blocos = [];
        foreach (var caixa in Componentes(cheias, ct))
        {
            if (caixa.Width < LarguraMinimaDoBloco || caixa.Height <= TracoMaximo)
            {
                continue;
            }

            // Letras grandes e juntas também sobrevivem à abertura, mas deixam a caixa quase vazia.
            using var recorte = new Mat(tinta, caixa);
            if (Cv2.CountNonZero(recorte) < TintaMinimaDoBloco * caixa.Width * caixa.Height)
            {
                continue;
            }

            blocos.Add(new Area(caixa.X, caixa.Y, caixa.Width, caixa.Height));
        }

        foreach (var area in blocos)
        {
            Pintar(tinta, new Caixa(area.X - 3, area.Y - 3, area.Largura + 6, area.Altura + 6));
        }

        return blocos;
    }

    private static List<LinhaDoMaster> Linhas(Mat tinta, CancellationToken ct)
    {
        List<LinhaDoMaster> linhas = [];
        foreach (var orientacao in new[] { OrientacaoDaLinha.Horizontal, OrientacaoDaLinha.Vertical })
        {
            var horizontal = orientacao == OrientacaoDaLinha.Horizontal;
            using var nucleo = Cv2.GetStructuringElement(
                MorphShapes.Rect,
                horizontal ? new Size(ComprimentoDaAbertura, 1) : new Size(1, ComprimentoDaAbertura));
            using var longas = new Mat();
            Cv2.MorphologyEx(tinta, longas, MorphTypes.Open, nucleo);
            foreach (var caixa in Componentes(longas, ct))
            {
                var (comprimento, espessura) = horizontal ? (caixa.Width, caixa.Height) : (caixa.Height, caixa.Width);
                if (espessura > TracoMaximo || comprimento < RazaoDaLinha * espessura)
                {
                    continue;
                }

                linhas.Add(new LinhaDoMaster(new Area(caixa.X, caixa.Y, caixa.Width, caixa.Height), orientacao));
            }
        }

        // Só depois das duas orientações: apagar antes cortaria em dois a linha que cruza outra.
        foreach (var area in linhas.Select(l => l.Area))
        {
            // Um pixel a mais de cada lado leva o serrilhado junto.
            Pintar(tinta, new Caixa(area.X - 1, area.Y - 1, area.Largura + 2, area.Altura + 2));
        }

        return [.. linhas.OrderBy(l => l.Area.Y).ThenBy(l => l.Area.X)];
    }

    private static List<Area> Regioes(Mat tinta, CancellationToken ct)
    {
        using var nucleo = Cv2.GetStructuringElement(
            MorphShapes.Rect, new Size(LarguraDaDilatacao, AlturaDaDilatacao));
        using var juntas = new Mat();
        Cv2.Dilate(tinta, juntas, nucleo);

        // A caixa da tinta é a do componente dilatado sem a metade do núcleo de cada lado.
        var (meiaLargura, meiaAltura) = (LarguraDaDilatacao / 2, AlturaDaDilatacao / 2);
        var (largura, altura) = (tinta.Width, tinta.Height);
        var caixas = Componentes(juntas, ct)
            .Select(c =>
            {
                var x = c.X == 0 ? 0 : c.X + meiaLargura;
                var y = c.Y == 0 ? 0 : c.Y + meiaAltura;
                var direita = c.Right >= largura ? largura : c.Right - meiaLargura;
                var baixo = c.Bottom >= altura ? altura : c.Bottom - meiaAltura;
                return new Rect(x, y, Math.Max(1, direita - x), Math.Max(1, baixo - y));
            })
            .ToList();
        if (caixas.Count > ComponentesDeUmScanSujo)
        {
            caixas.RemoveAll(c => c.Width < LadoDoRuido && c.Height < LadoDoRuido);
        }

        Juntar(caixas, ct);
        return
        [
            .. caixas.Where(c => c.Width >= LadoDoRuido && c.Height >= LadoDoRuido)
                .OrderBy(c => c.Y).ThenBy(c => c.X)
                .Select(c => new Area(c.X, c.Y, c.Width, c.Height)),
        ];
    }

    /// <summary>Junta as caixas sobrepostas e os acentos soltos (baixos e logo acima ou abaixo de uma linha).</summary>
    private static void Juntar(List<Rect> caixas, CancellationToken ct)
    {
        for (var i = 0; i < caixas.Count; i++)
        {
            ct.ThrowIfCancellationRequested();
            for (var j = i + 1; j < caixas.Count; j++)
            {
                if (!Unem(caixas[i], caixas[j]))
                {
                    continue;
                }

                caixas[i] |= caixas[j];
                caixas.RemoveAt(j);
                // A caixa cresceu: pode alcançar outras já vistas.
                j = i;
            }
        }
    }

    private static bool Unem(Rect a, Rect b)
    {
        if (a.Left >= b.Right || b.Left >= a.Right || (a | b).Height > AlturaMaximaDaUniao)
        {
            return false;
        }

        var intervalo = Math.Max(a.Top, b.Top) - Math.Min(a.Bottom, b.Bottom);
        var (menor, maior) = a.Height <= b.Height ? (a.Height, b.Height) : (b.Height, a.Height);
        return intervalo < 0 || (menor < 0.5 * maior && intervalo <= 0.35 * maior);
    }

    internal static IEnumerable<Rect> Componentes(Mat mascara, CancellationToken ct)
    {
        using var rotulos = new Mat();
        using var medidas = new Mat();
        using var centros = new Mat();
        var total = Cv2.ConnectedComponentsWithStats(mascara, rotulos, medidas, centros);
        List<Rect> caixas = new(total);
        // O rótulo 0 é o papel.
        for (var i = 1; i < total; i++)
        {
            ct.ThrowIfCancellationRequested();
            caixas.Add(new Rect(
                medidas.At<int>(i, (int)ConnectedComponentsTypes.Left),
                medidas.At<int>(i, (int)ConnectedComponentsTypes.Top),
                medidas.At<int>(i, (int)ConnectedComponentsTypes.Width),
                medidas.At<int>(i, (int)ConnectedComponentsTypes.Height)));
        }

        return caixas;
    }

    private static void Pintar(Mat tinta, Caixa caixa)
    {
        var x = Math.Max(0, (int)caixa.X);
        var y = Math.Max(0, (int)caixa.Y);
        var direita = Math.Min(tinta.Width, (int)Math.Ceiling(caixa.Direita));
        var baixo = Math.Min(tinta.Height, (int)Math.Ceiling(caixa.Base));
        if (direita > x && baixo > y)
        {
            Cv2.Rectangle(tinta, new Rect(x, y, direita - x, baixo - y), Scalar.All(0), -1);
        }
    }
}
