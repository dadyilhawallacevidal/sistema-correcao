using OmrEngine.Contracts;
using OmrEngine.Imaging;
using OmrEngine.Layouts;
using OpenCvSharp;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using Xunit;
using ZXing.QrCode.Internal;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>O que o candidato marcou no cartão sintético.</summary>
internal sealed record Preenchimento(
    IReadOnlyDictionary<int, string> Respostas, IReadOnlySet<string> Flags, string Codigo)
{
    public static Preenchimento Nenhum { get; } = new(new Dictionary<int, string>(), new HashSet<string>(), string.Empty);

    /// <summary>Uma alternativa por questão, com algumas em branco e algumas com duas marcas; duas flags e duas letras.</summary>
    public static Preenchimento Variado(GeometriaGerada geometria)
    {
        var respostas = new Dictionary<int, string>();
        foreach (var questao in geometria.Questoes)
        {
            var total = questao.Alternativas.Count;
            var escolhida = questao.Numero * 7 % total;
            var letras = questao.Numero % 9 == 0 ? string.Empty
                : questao.Numero % 11 == 0 ? string.Concat(new[] { escolhida, (escolhida + 1) % total }.Order().Select(Letra))
                : Letra(escolhida).ToString();
            respostas[questao.Numero] = letras;
        }

        return new Preenchimento(
            respostas,
            geometria.Flags.Where((_, i) => i % 3 == 0).Select(f => f.Nome).ToHashSet(StringComparer.Ordinal),
            geometria.Codigo.Count == 0 ? string.Empty : $"{geometria.Codigo[2].Letra}{geometria.Codigo[^1].Letra}");
    }

    private static char Letra(int indice) => (char)('A' + indice);
}

/// <summary>Onde o papel caiu no scanner. Deslocamentos em pontos do master.</summary>
/// <remarks>
/// <paramref name="Reticula"/> imita o scanner real em preto e branco, que guarda o cinza como pontos (matriz de
/// Bayer 4×4) em vez de cortá-lo num limiar; vale sobre <paramref name="Binaria"/>.
/// </remarks>
internal sealed record Digitalizacao(
    double Escala, double Graus, double Dx, double Dy, bool Binaria = true, bool Reticula = false)
{
    public static Digitalizacao Reta { get; } = new(1.0, 0, 0, 0);
}

/// <summary>Um desenho renderizado como o sistema o publica: master, layout do motor e referência de alinhamento.</summary>
internal sealed record CartaoRenderizado(
    byte[] Master,
    GeometriaGerada Geometria,
    TemplateLayout Layout,
    IReadOnlyList<Circulo> Detectados,
    IReadOnlyList<AvisoDeLayout> Avisos);

/// <summary>Renderiza um desenho, "imprime" o candidato nele, digitaliza a 200 dpi e lê com o motor.</summary>
internal static class CartaoSintetico
{
    public const string ConteudoQr = "1;32;100;201;5;0001234-5";

    private const int LarguraDoScan = 1654;
    private const int AlturaDoScan = 2339;

    /// <summary>Acima do meio-tom: o scanner em preto e branco não perde o traço fino.</summary>
    private const int LimiarDoScanner = 170;

    private static readonly MotorDoDesenho Motor = new();
    private static readonly DesenhistaDeMaster Desenhista = new();

    /// <summary>Exige que o desenho passe em todas as regras e devolve o que a renderização produz.</summary>
    public static CartaoRenderizado Renderizar(
        DocumentoDesenho documento, Template template, ImagensDoDesenho? imagens = null)
    {
        var perfil = template.PerfilEfetivo();
        imagens ??= ImagensDoDesenho.Nenhuma;
        var caixas = Desenhista.MedirTextos(documento, imagens: imagens);
        var dimensoes = imagens.PorId.ToDictionary(p => p.Key, p => new DimensoesDeImagem(p.Value.Largura, p.Value.Altura));
        Assert.Empty(ValidadorDeDesenho.Validar(
            documento, template, perfil, caixas, dimensoes, Desenhista.MedirFundo(documento, imagens)));
        Assert.Null(Motor.VerificarAgrupamento(documento, template.QtdAlternativas));

        var master = Desenhista.Desenhar(documento, perfil, LogosDoDesenho.Nenhum, imagens: imagens);
        var geometria = GeometriaDoDesenho.Bolhas(documento, perfil);
        var json = Motor.SerializarLayout("1", template.VersaoTxtEfetiva, geometria);
        var layout = TemplateLayoutJson.Desserializar(json) with { ReferenciaPng = Motor.GerarReferencia(master.Png) };
        var detectados = Motor.DetectarBolhas(master.Png);
        var avisos = ConferenciaDoDesenho.Conferir(documento, geometria, detectados, caixas, Motor.ContarQuestoes);
        return new CartaoRenderizado(master.Png, geometria, layout, detectados, [.. master.Avisos, .. avisos]);
    }

    /// <summary>Marca, imprime o QR e os dados do aluno, digitaliza e lê; falha se algo lido difere do marcado.</summary>
    public static void LerEConferir(
        CartaoRenderizado cartao, DocumentoDesenho documento, Preenchimento marcas, Digitalizacao digitalizacao,
        bool semRevisao = false)
    {
        using var leitor = new OmrReader(new OpcoesLeitura());

        var leitura = leitor.Ler(Digitalizar(cartao, documento, marcas, digitalizacao), cartao.Layout);

        var contexto = $"{digitalizacao} confiança {leitura.ConfiancaRegistro:0.00}: {string.Join(" | ", leitura.Avisos)}";
        Assert.True(leitura.QrCode == ConteudoQr, $"QR '{leitura.QrCode}'. {contexto}");
        var erradas = leitura.Respostas
            .Select(r => (r.Numero, Lido: string.Concat(r.Marcas.Where(m => m.Marcada).Select(m => m.Letra)), r.Marcas))
            .Where(r => r.Lido != marcas.Respostas.GetValueOrDefault(r.Numero, string.Empty) || r.Marcas.Any(m => m.Duvidosa))
            .Select(r => $"{r.Numero}: '{r.Lido}' [{string.Join(' ', r.Marcas.Select(m => $"{m.Preenchimento:0.00}"))}]")
            .ToList();
        Assert.True(erradas.Count == 0, $"{erradas.Count} questões erradas ({string.Join("; ", erradas.Take(8))}). {contexto}");
        Assert.DoesNotContain(
            leitura.Respostas.SelectMany(r => r.Marcas)
                .Concat(leitura.CodigoDeficiencia?.Marcas ?? [])
                .Concat(leitura.MarcasFlags?.Values ?? []),
            m => m.ForaDaBolha);
        Assert.False(semRevisao && leitura.RequerRevisao, contexto);
        Assert.Equal(cartao.Geometria.Questoes.Count, leitura.Respostas.Count);
        Assert.Equal(
            cartao.Geometria.Flags.ToDictionary(f => f.Nome, f => marcas.Flags.Contains(f.Nome)),
            leitura.Flags);
        if (cartao.Geometria.Codigo.Count > 0)
        {
            var codigo = leitura.CodigoDeficiencia!;
            Assert.Equal(marcas.Codigo, string.Concat(codigo.Marcas.Where(m => m.Marcada).Select(m => m.Letra)));
            Assert.DoesNotContain(codigo.Marcas, m => m.Duvidosa);
        }
    }

    private static byte[] Digitalizar(
        CartaoRenderizado cartao, DocumentoDesenho documento, Preenchimento marcas, Digitalizacao d)
    {
        using var papel = Cv2.ImDecode(cartao.Master, ImreadModes.Grayscale);
        var geometria = cartao.Geometria;
        foreach (var (numero, letras) in marcas.Respostas)
        {
            var questao = geometria.Questoes.Single(q => q.Numero == numero);
            foreach (var letra in letras)
            {
                Pintar(papel, questao.Alternativas[letra - 'A']);
            }
        }

        foreach (var flag in geometria.Flags.Where(f => marcas.Flags.Contains(f.Nome)))
        {
            Pintar(papel, flag.Bolha);
        }

        foreach (var bolha in geometria.Codigo.Where(c => marcas.Codigo.Contains(c.Letra)))
        {
            Pintar(papel, bolha.Bolha);
        }

        foreach (var campo in documento.Elementos.OfType<ElementoCampoAluno>())
        {
            Cv2.PutText(
                papel, $"{campo.Campo}: DADO SINTETICO 0001", new Point(campo.X + 10, campo.Y + campo.Altura - 15),
                HersheyFonts.HersheySimplex, 1.4, Scalar.All(0), 3);
        }

        DesenharQr(papel, geometria.Qr);

        // Gira e escala em torno do centro da folha e desloca; a digitalização reduz para 200 dpi pela média da área.
        using var matriz = Cv2.GetRotationMatrix2D(new Point2f(papel.Width / 2f, papel.Height / 2f), d.Graus, d.Escala);
        matriz.Set(0, 2, matriz.At<double>(0, 2) + d.Dx);
        matriz.Set(1, 2, matriz.At<double>(1, 2) + d.Dy);
        using var folha = new Mat();
        Cv2.WarpAffine(
            papel, folha, matriz, papel.Size(), InterpolationFlags.Linear, BorderTypes.Constant, Scalar.All(255));
        using var scan = new Mat();
        Cv2.Resize(folha, scan, new Size(LarguraDoScan, AlturaDoScan), 0, 0, InterpolationFlags.Area);
        using var final = new Mat();
        if (d.Reticula)
        {
            Reticular(scan, final);
        }
        else if (d.Binaria)
        {
            Cv2.Threshold(scan, final, LimiarDoScanner, 255, ThresholdTypes.Binary);
        }
        else
        {
            // Papel cinza com granulado (semente fixa), para o motor seguir o caminho de scan em tons de cinza.
            scan.ConvertTo(final, MatType.CV_8UC1, 235.0 / 255.0);
            var granulado = new byte[final.Rows * final.Cols];
            new Random(42).NextBytes(granulado);
            for (var i = 0; i < granulado.Length; i++)
            {
                granulado[i] %= 12;
            }

            using var ruido = Mat.FromPixelData(final.Rows, final.Cols, MatType.CV_8UC1, granulado);
            Cv2.Subtract(final, ruido, final);
        }

        Cv2.ImEncode(".png", final, out var png);
        return png;
    }

    private static void Reticular(Mat cinza, Mat saida)
    {
        byte[] bayer = [0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5];
        cinza.CopyTo(saida);
        var (largura, altura) = (saida.Width, saida.Height);
        for (var y = 0; y < altura; y++)
        {
            for (var x = 0; x < largura; x++)
            {
                var limiar = (bayer[((y % 4) * 4) + (x % 4)] * 16) + 8;
                saida.Set(y, x, saida.At<byte>(y, x) > limiar ? (byte)255 : (byte)0);
            }
        }
    }

    private static void Pintar(Mat papel, Circulo bolha)
        => Cv2.Circle(
            papel, new Point((int)Math.Round(bolha.X), (int)Math.Round(bolha.Y)), (int)bolha.Raio - 2, Scalar.All(0), -1);

    private static void DesenharQr(Mat papel, Area area)
    {
        var matriz = Encoder.encode(ConteudoQr, ErrorCorrectionLevel.H).Matrix;
        const int margem = 4;
        var modulo = Math.Min(area.Largura, area.Altura) / (matriz.Width + (2 * margem));
        for (var i = 0; i < matriz.Width; i++)
        {
            for (var j = 0; j < matriz.Height; j++)
            {
                if (matriz[i, j] == 1)
                {
                    Cv2.Rectangle(
                        papel,
                        new Rect(area.X + ((i + margem) * modulo), area.Y + ((j + margem) * modulo), modulo, modulo),
                        Scalar.All(0),
                        -1);
                }
            }
        }
    }
}
