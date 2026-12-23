using System.Globalization;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Comum.Fontes;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Contracts;
using SkiaSharp;
using ZXing;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace SistemaCorrecao.Avaliacoes.Infra.Documentos;

/// <summary>
/// PDF pelo backend do SkiaSharp (MIT). O PDFsharp 6.5 não serve: é AGPL ou comercial e recusa gerar sem
/// uma licença carregada.
/// </summary>
public sealed class GeradorDeDocumentosPdf : IGeradorDeDocumentos
{
    private const float LarguraA4 = 595.276f;
    private const float AlturaA4 = 841.89f;
    private const float Margem = 40;
    private const float AlturaDaLinha = 22;
    private const float FonteMinima = 6;
    private const int ZonaDeSilencio = 4;

    private static readonly float[] Colunas = [30, 90, 230];

    public DocumentoGerado Cartoes(ModeloDeImpressao modelo, IReadOnlyList<CartaoImpresso> cartoes)
    {
        // A mesma instância em todas as páginas: o master entra uma vez no arquivo.
        using var master = SKImage.FromEncodedData(modelo.Master)
            ?? throw new InvalidOperationException("O master do template não é uma imagem válida.");
        // As posições são pixels do master normalizado, que ocupa a largura da folha A4.
        var escala = LarguraA4 / modelo.Largura;
        var altura = modelo.Altura * escala;

        return Gerar(cartoes.Count, (grafico, indice) =>
        {
            grafico.DrawImage(master, SKRect.Create(0, 0, LarguraA4, altura), new SKSamplingOptions(SKCubicResampler.Mitchell));
            foreach (var posicao in modelo.Posicoes)
            {
                var area = SKRect.Create(
                    (float)posicao.X * escala, (float)posicao.Y * escala,
                    (float)posicao.Largura * escala, (float)posicao.Altura * escala);
                DesenharCampo(grafico, posicao, area, cartoes[indice]);
            }
        }, altura);
    }

    public DocumentoGerado ListaDePresenca(CabecalhoDaLista cabecalho, IReadOnlyList<AlunoDaLista> alunos)
    {
        const float topoDaTabela = Margem + 100;
        var linhasPorPagina = (int)((AlturaA4 - topoDaTabela - Margem - 20) / AlturaDaLinha) - 1;
        var paginas = Math.Max(1, (int)Math.Ceiling(alunos.Count / (double)linhasPorPagina));

        return Gerar(paginas, (grafico, indice) =>
        {
            DesenharCabecalho(grafico, cabecalho);
            DesenharTabela(grafico, topoDaTabela, [.. alunos.Skip(indice * linhasPorPagina).Take(linhasPorPagina)], indice * linhasPorPagina);
            Escrever(
                grafico,
                $"Página {indice + 1} de {paginas}",
                8,
                SKRect.Create(Margem, AlturaA4 - Margem, LarguraA4 - 2 * Margem, 12),
                aDireita: true);
        }, AlturaA4);
    }

    private static DocumentoGerado Gerar(int paginas, Action<SKCanvas, int> desenhar, float altura)
    {
        using var saida = new MemoryStream();
        using (var documento = SKDocument.CreatePdf(saida))
        {
            for (var indice = 0; indice < paginas; indice++)
            {
                desenhar(documento.BeginPage(LarguraA4, altura), indice);
                documento.EndPage();
            }

            documento.Close();
        }

        return new DocumentoGerado(saida.ToArray(), paginas);
    }

    private static void DesenharCampo(SKCanvas grafico, PosicaoRef posicao, SKRect area, CartaoImpresso cartao)
    {
        if (posicao.Campo == CampoDoCartao.Qr)
        {
            DesenharQr(grafico, area, cartao.ConteudoQr);
            return;
        }

        var texto = posicao.Campo switch
        {
            CampoDoCartao.Nome => cartao.Nome,
            CampoDoCartao.Matricula => cartao.Matricula,
            CampoDoCartao.Turma => cartao.Turma,
            _ => cartao.Unidade,
        };
        Escrever(grafico, texto, (float)posicao.TamanhoFonte, area);
    }

    /// <summary>QR em vetor, correção H, com a zona de silêncio dentro da posição (contrato, 4.1).</summary>
    private static void DesenharQr(SKCanvas grafico, SKRect area, string conteudo)
    {
        var matriz = new QRCodeWriter().encode(
            conteudo,
            BarcodeFormat.QR_CODE,
            0,
            0,
            new Dictionary<EncodeHintType, object>
            {
                [EncodeHintType.ERROR_CORRECTION] = ErrorCorrectionLevel.H,
                [EncodeHintType.MARGIN] = ZonaDeSilencio,
            });

        var lado = Math.Min(area.Width, area.Height);
        var modulo = lado / matriz.Width;
        using var branco = new SKPaint { Color = SKColors.White, IsAntialias = false };
        using var preto = new SKPaint { Color = SKColors.Black, IsAntialias = false };
        grafico.DrawRect(SKRect.Create(area.Left, area.Top, lado, lado), branco);
        for (var y = 0; y < matriz.Height; y++)
        {
            // Módulos vizinhos viram um retângulo só, para não sobrar risco entre eles na impressão.
            for (var x = 0; x < matriz.Width; x++)
            {
                var inicio = x;
                while (x < matriz.Width && matriz[x, y])
                {
                    x++;
                }

                if (x > inicio)
                {
                    grafico.DrawRect(
                        SKRect.Create(area.Left + inicio * modulo, area.Top + y * modulo, (x - inicio) * modulo, modulo + 0.05f),
                        preto);
                }
            }
        }
    }

    private static void DesenharCabecalho(SKCanvas grafico, CabecalhoDaLista cabecalho)
    {
        var largura = LarguraA4 - 2 * Margem;
        var cultura = CultureInfo.InvariantCulture;
        Escrever(grafico, "Lista de presença", 16, SKRect.Create(Margem, Margem, largura, 20), negrito: true);
        Escrever(grafico, cabecalho.Simulado, 11, SKRect.Create(Margem, Margem + 24, largura, 14));
        Escrever(
            grafico,
            $"Simulado {cabecalho.Codigo} · aplicação de {cabecalho.Inicio.ToString("dd/MM/yyyy", cultura)} a {cabecalho.Fim.ToString("dd/MM/yyyy", cultura)}",
            10,
            SKRect.Create(Margem, Margem + 42, largura, 13));
        Escrever(grafico, cabecalho.Unidade, 10, SKRect.Create(Margem, Margem + 58, largura, 13));
        Escrever(grafico, $"Turma {cabecalho.Turma} · {cabecalho.Turno}", 10, SKRect.Create(Margem, Margem + 74, largura, 13));
    }

    private static void DesenharTabela(SKCanvas grafico, float topo, IReadOnlyList<AlunoDaLista> alunos, int anteriores)
    {
        var direita = LarguraA4 - Margem;
        var linhas = alunos.Count + 1;
        var fundo = topo + linhas * AlturaDaLinha;
        using var traco = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 0.5f };

        for (var i = 0; i <= linhas; i++)
        {
            grafico.DrawLine(Margem, topo + i * AlturaDaLinha, direita, topo + i * AlturaDaLinha, traco);
        }

        var x = Margem;
        foreach (var coluna in Colunas)
        {
            grafico.DrawLine(x, topo, x, fundo, traco);
            x += coluna;
        }

        grafico.DrawLine(x, topo, x, fundo, traco);
        grafico.DrawLine(direita, topo, direita, fundo, traco);

        Linha(grafico, topo, "Nº", "Matrícula", "Nome", "Assinatura", negrito: true);
        for (var i = 0; i < alunos.Count; i++)
        {
            Linha(
                grafico,
                topo + (i + 1) * AlturaDaLinha,
                (anteriores + i + 1).ToString(CultureInfo.InvariantCulture),
                alunos[i].Matricula,
                alunos[i].Nome,
                string.Empty);
        }
    }

    private static void Linha(
        SKCanvas grafico, float y, string numero, string matricula, string nome, string assinatura, bool negrito = false)
    {
        var x = Margem;
        string[] textos = [numero, matricula, nome, assinatura];
        for (var i = 0; i < textos.Length; i++)
        {
            var largura = i < Colunas.Length ? Colunas[i] : LarguraA4 - Margem - x;
            Escrever(grafico, textos[i], 9, SKRect.Create(x + 4, y, largura - 8, AlturaDaLinha), negrito);
            x += largura;
        }
    }

    /// <summary>Centrado na altura; o que não cabe diminui a fonte e, no limite, é cortado.</summary>
    private static void Escrever(
        SKCanvas grafico, string texto, float tamanho, SKRect area, bool negrito = false, bool aDireita = false)
    {
        if (texto.Length == 0)
        {
            return;
        }

        using var fonte = new SKFont(FontesDejaVu.Obter(negrito), tamanho) { Subpixel = true, Hinting = SKFontHinting.None };
        using var tinta = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        while (fonte.Size > FonteMinima && fonte.MeasureText(texto) > area.Width)
        {
            fonte.Size -= 0.5f;
        }

        var cabe = texto;
        for (var n = texto.Length - 1; n > 0 && fonte.MeasureText(cabe) > area.Width; n--)
        {
            cabe = texto[..n].TrimEnd() + "…";
        }

        var metricas = fonte.Metrics;
        grafico.DrawText(
            cabe,
            aDireita ? area.Right : area.Left,
            area.MidY - (metricas.Ascent + metricas.Descent) / 2,
            aDireita ? SKTextAlign.Right : SKTextAlign.Left,
            fonte,
            tinta);
    }
}
