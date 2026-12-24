using OpenCvSharp;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;

/// <summary>
/// Lê no master o que a conversão da geometria não vê: a cor dos anéis, a letra dentro da bolha, o fundo cinza da
/// numeração e a cor dos números. Lê antes de qualquer máscara.
/// </summary>
internal static class EstilosDoMaster
{
    /// <summary>
    /// Fração de pixels escuros no disco interno (0,6 raio), na mediana das bolhas da grade, a partir da qual há letra.
    /// Calibrado com cartões sintéticos: sem letra fica em 0; com a letra cinza-clara do desenhista, acima de 0,08.
    /// </summary>
    public const double TintaMinimaDaLetra = 0.04;

    /// <summary>Cinza abaixo disto é tinta: fica no branco o bastante para pegar a letra clara e o anel colorido.</summary>
    private const int LimiarDaTinta = 190;

    private const int LimiarDoNumero = 140;

    /// <summary>Diferença entre o maior e o menor canal abaixo da qual a cor é preto ou cinza.</summary>
    private const int CromaMinima = 40;

    /// <summary>Fração das linhas de questão com o bloco cinza ao lado para a numeração ter fundo.</summary>
    private const double LinhasComFundo = 0.6;

    public static Dictionary<string, EstiloRecuperado> Ler(
        Mat colorido, Mat cinza, DocumentoDesenho documento, GeometriaGerada geometria, CancellationToken ct)
    {
        var raio = documento.Bolha.Raio;
        var espessura = documento.Bolha.Espessura;
        Dictionary<string, EstiloRecuperado> estilos = new(StringComparer.Ordinal);
        using var blocos = SegmentadorDeMaster.TonsDeBloco(cinza);
        var faixasCinzas = SegmentadorDeMaster.Componentes(blocos, ct).ToList();
        foreach (var elemento in documento.Elementos)
        {
            ct.ThrowIfCancellationRequested();
            switch (elemento)
            {
                case ElementoGradeDeQuestoes grade:
                    var bolhas = GeometriaDoDesenho.BolhasDaGrade(grade).ToList();
                    var centros = bolhas.Select(b => (b.X, b.Y)).ToList();
                    var fundo = grade.Numeracao && TemFundo(faixasCinzas, grade, bolhas, raio)
                        && FundoCabe(grade with { FundoNumeracao = FundoDaNumeracao.Cinza }, raio, geometria);
                    estilos[grade.Id] = new EstiloRecuperado(
                        CorDoAnel(colorido, cinza, centros, raio, espessura),
                        LetraNaBolha: TemLetra(cinza, centros, raio),
                        FundoCinza: fundo,
                        CorNumeracao: grade.Numeracao
                            ? CorDosNumeros(colorido, cinza, grade, bolhas, raio)
                            : CorDoDesenho.Preto);
                    break;
                case ElementoQuadroDeFlags quadro:
                    estilos[quadro.Id] = new EstiloRecuperado(CorDoAnel(
                        colorido, cinza, [.. GeometriaDoDesenho.BolhasDoQuadro(quadro).Select(b => (b.X, b.Y))], raio,
                        espessura));
                    break;
                case ElementoCodigoDeficiencia codigo:
                    estilos[codigo.Id] = new EstiloRecuperado(CorDoAnel(
                        colorido, cinza,
                        [.. geometria.Codigo.Select(c => ((int)Math.Round(c.Bolha.X), (int)Math.Round(c.Bolha.Y)))], raio,
                        espessura));
                    break;
            }
        }

        return estilos;
    }

    /// <summary>A mediana, entre as bolhas, da fração de tinta no miolo.</summary>
    public static double TintaNoMiolo(Mat cinza, IReadOnlyList<(int X, int Y)> centros, int raio)
    {
        var miolo = Math.Max(2, (int)Math.Round(0.6 * raio));
        var fracoes = centros.Select(centro =>
        {
            var (total, tinta) = (0, 0);
            foreach (var (x, y) in Disco(cinza, centro, 0, miolo))
            {
                total++;
                if (cinza.At<byte>(y, x) < LimiarDaTinta)
                {
                    tinta++;
                }
            }

            return total == 0 ? 0 : (double)tinta / total;
        }).Order().ToList();
        return fracoes.Count == 0 ? 0 : fracoes[fracoes.Count / 2];
    }

    private static bool TemLetra(Mat cinza, IReadOnlyList<(int X, int Y)> centros, int raio)
        => TintaNoMiolo(cinza, centros, raio) >= TintaMinimaDaLetra;

    private static string CorDoAnel(
        Mat colorido, Mat cinza, IReadOnlyList<(int X, int Y)> centros, int raio, int espessura)
    {
        List<Vec3b> pixels = [];
        foreach (var centro in centros)
        {
            pixels.AddRange(Disco(cinza, centro, raio - espessura - 2, raio + 2)
                .Where(p => cinza.At<byte>(p.Y, p.X) < LimiarDaTinta)
                .Select(p => colorido.At<Vec3b>(p.Y, p.X)));
        }

        var cor = CorDominante(pixels);
        // Um anel que ficaria reprovado (claro demais) sai preto: o cartão recuperado precisa ser legível.
        return CorDoDesenho.Luminancia(cor) > CorDoDesenho.LuminanciaMaximaDaBolha ? CorDoDesenho.Preto : cor;
    }

    /// <summary>Os glifos ao lado da primeira coluna: uma cor só para a grade.</summary>
    private static string CorDosNumeros(
        Mat colorido, Mat cinza, ElementoGradeDeQuestoes grade, IReadOnlyList<BolhaDaGrade> bolhas, int raio)
    {
        var largura = Math.Max(2.5 * grade.PassoAlternativa, 9 * raio);
        List<Vec3b> pixels = [];
        foreach (var bolha in bolhas.Where(b => b.Coluna == 0 && b.Alternativa == 0))
        {
            var (esquerda, direita) = (
                Math.Max(0, (int)(bolha.X - largura)), Math.Min(cinza.Width, (int)(bolha.X - (1.6 * raio))));
            var (topo, baixo) = (Math.Max(0, bolha.Y - (int)(0.7 * raio)), Math.Min(cinza.Height, bolha.Y + (int)(0.7 * raio)));
            for (var y = topo; y < baixo; y++)
            {
                for (var x = esquerda; x < direita; x++)
                {
                    if (cinza.At<byte>(y, x) < LimiarDoNumero)
                    {
                        pixels.Add(colorido.At<Vec3b>(y, x));
                    }
                }
            }
        }

        return CorDominante(pixels);
    }

    /// <summary>A mediana por canal da metade mais escura (a borda suavizada clareia a cor); quase cinza = preto.</summary>
    private static string CorDominante(IReadOnlyList<Vec3b> pixels)
    {
        if (pixels.Count == 0)
        {
            return CorDoDesenho.Preto;
        }

        var escuros = pixels
            .OrderBy(p => (299 * p.Item2) + (587 * p.Item1) + (114 * p.Item0))
            .Take((pixels.Count + 1) / 2)
            .ToList();
        int Mediana(Func<Vec3b, byte> canal) => escuros.Select(canal).Order().ElementAt(escuros.Count / 2);
        // OpenCV guarda em BGR.
        var (r, g, b) = (Mediana(p => p.Item2), Mediana(p => p.Item1), Mediana(p => p.Item0));
        return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < CromaMinima
            ? CorDoDesenho.Preto
            : $"#{r:x2}{g:x2}{b:x2}";
    }

    private static bool TemFundo(
        IReadOnlyList<Rect> faixasCinzas, ElementoGradeDeQuestoes grade, IReadOnlyList<BolhaDaGrade> bolhas, int raio)
    {
        var largura = Math.Max(2.5 * grade.PassoAlternativa, 9 * raio);
        var primeiras = bolhas.Where(b => b.Alternativa == 0).ToList();
        var comFundo = primeiras.Count(bolha => faixasCinzas.Any(c =>
            c.Width >= raio && c.Width <= 5 * raio && c.X >= bolha.X - largura && c.Right <= bolha.X + 2
            && c.Y <= bolha.Y && c.Bottom >= bolha.Y));
        return primeiras.Count > 0 && comFundo >= LinhasComFundo * primeiras.Count;
    }

    /// <summary>O fundo que o desenho imprimiria não pode sair da página nem encostar no QR ou numa bolha.</summary>
    private static bool FundoCabe(ElementoGradeDeQuestoes grade, int raio, GeometriaGerada geometria)
    {
        var pagina = new Caixa(0, 0, DocumentoDesenho.PaginaA4.Largura, DocumentoDesenho.PaginaA4.Altura);
        var qr = Caixa.Da(geometria.Qr);
        // Um ponto de tolerância: a bolha reconstruída pode andar até a da conversão.
        var minima = (CaixasDeTinta.DistanciaDoFundoDaNumeracao * raio) - ConversorDeLayout.Tolerancia;
        return CaixasDeTinta.FundosDaNumeracao(grade, raio).All(caixa =>
            caixa.DentroDe(pagina) && !caixa.Sobrepoe(qr)
            && geometria.Circulos().All(b => caixa.DistanciaAte(b.X, b.Y) >= minima));
    }

    /// <summary>Os pixels da imagem entre os dois raios em volta do centro.</summary>
    private static IEnumerable<(int X, int Y)> Disco(Mat imagem, (int X, int Y) centro, int interno, int externo)
    {
        var (largura, altura) = (imagem.Width, imagem.Height);
        for (var y = Math.Max(0, centro.Y - externo); y <= Math.Min(altura - 1, centro.Y + externo); y++)
        {
            for (var x = Math.Max(0, centro.X - externo); x <= Math.Min(largura - 1, centro.X + externo); x++)
            {
                var distancia = ((x - centro.X) * (x - centro.X)) + ((y - centro.Y) * (y - centro.Y));
                if (distancia <= externo * externo && distancia >= interno * interno)
                {
                    yield return (x, y);
                }
            }
        }
    }
}
