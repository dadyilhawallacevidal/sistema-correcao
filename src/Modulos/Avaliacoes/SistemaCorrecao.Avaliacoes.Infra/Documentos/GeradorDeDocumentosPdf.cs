using System.Globalization;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Contracts;
using ZXing;
using ZXing.QrCode;
using ZXing.QrCode.Internal;

namespace SistemaCorrecao.Avaliacoes.Infra.Documentos;

public sealed class GeradorDeDocumentosPdf : IGeradorDeDocumentos
{
    private const double LarguraA4 = 595.276;
    private const double AlturaA4 = 841.89;
    private const double Margem = 40;
    private const double AlturaDaLinha = 22;
    private const double FonteMinima = 6;
    private const int ZonaDeSilencio = 4;

    private static readonly double[] Colunas = [30, 90, 230];

    public GeradorDeDocumentosPdf() => FontesDejaVu.Registrar();

    public DocumentoGerado Cartoes(ModeloDeImpressao modelo, IReadOnlyList<CartaoImpresso> cartoes)
    {
        using var documento = new PdfDocument();
        // A mesma instância em todas as páginas: o master entra uma vez no arquivo.
        using var origem = new MemoryStream(modelo.Master, writable: false);
        using var master = XImage.FromStream(origem);
        // As posições são pixels do master normalizado, que ocupa a largura da folha A4.
        var escala = LarguraA4 / modelo.Largura;

        foreach (var cartao in cartoes)
        {
            var pagina = documento.AddPage();
            pagina.Width = XUnit.FromPoint(LarguraA4);
            pagina.Height = XUnit.FromPoint(modelo.Altura * escala);
            using var grafico = XGraphics.FromPdfPage(pagina);
            grafico.DrawImage(master, 0, 0, LarguraA4, modelo.Altura * escala);

            foreach (var posicao in modelo.Posicoes)
            {
                var area = new XRect(
                    posicao.X * escala, posicao.Y * escala, posicao.Largura * escala, posicao.Altura * escala);
                DesenharCampo(grafico, posicao, area, cartao);
            }
        }

        return Salvar(documento);
    }

    public DocumentoGerado ListaDePresenca(CabecalhoDaLista cabecalho, IReadOnlyList<AlunoDaLista> alunos)
    {
        const double topoDaTabela = Margem + 100;
        var linhasPorPagina = (int)((AlturaA4 - topoDaTabela - Margem - 20) / AlturaDaLinha) - 1;
        var paginas = Math.Max(1, (int)Math.Ceiling(alunos.Count / (double)linhasPorPagina));

        using var documento = new PdfDocument();
        for (var indice = 0; indice < paginas; indice++)
        {
            var pagina = documento.AddPage();
            pagina.Width = XUnit.FromPoint(LarguraA4);
            pagina.Height = XUnit.FromPoint(AlturaA4);
            using var grafico = XGraphics.FromPdfPage(pagina);

            DesenharCabecalho(grafico, cabecalho);
            DesenharTabela(grafico, topoDaTabela, [.. alunos.Skip(indice * linhasPorPagina).Take(linhasPorPagina)], indice * linhasPorPagina);
            grafico.DrawString(
                $"Página {indice + 1} de {paginas}",
                Fonte(8),
                XBrushes.Black,
                new XRect(Margem, AlturaA4 - Margem, LarguraA4 - 2 * Margem, 12),
                XStringFormats.CenterRight);
        }

        return Salvar(documento);
    }

    private static void DesenharCampo(XGraphics grafico, PosicaoRef posicao, XRect area, CartaoImpresso cartao)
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
        Escrever(grafico, texto, posicao.TamanhoFonte, area);
    }

    /// <summary>QR em vetor, correção H, com a zona de silêncio dentro da posição (contrato, 4.1).</summary>
    private static void DesenharQr(XGraphics grafico, XRect area, string conteudo)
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
        grafico.DrawRectangle(XBrushes.White, area.X, area.Y, lado, lado);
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
                    grafico.DrawRectangle(
                        XBrushes.Black, area.X + inicio * modulo, area.Y + y * modulo, (x - inicio) * modulo, modulo + 0.05);
                }
            }
        }
    }

    private static void DesenharCabecalho(XGraphics grafico, CabecalhoDaLista cabecalho)
    {
        var largura = LarguraA4 - 2 * Margem;
        var cultura = CultureInfo.InvariantCulture;
        Escrever(grafico, "Lista de presença", 16, new XRect(Margem, Margem, largura, 20), negrito: true);
        Escrever(grafico, cabecalho.Simulado, 11, new XRect(Margem, Margem + 24, largura, 14));
        Escrever(
            grafico,
            $"Simulado {cabecalho.Codigo} · aplicação de {cabecalho.Inicio.ToString("dd/MM/yyyy", cultura)} a {cabecalho.Fim.ToString("dd/MM/yyyy", cultura)}",
            10,
            new XRect(Margem, Margem + 42, largura, 13));
        Escrever(grafico, cabecalho.Unidade, 10, new XRect(Margem, Margem + 58, largura, 13));
        Escrever(grafico, $"Turma {cabecalho.Turma} · {cabecalho.Turno}", 10, new XRect(Margem, Margem + 74, largura, 13));
    }

    private static void DesenharTabela(XGraphics grafico, double topo, IReadOnlyList<AlunoDaLista> alunos, int anteriores)
    {
        var direita = LarguraA4 - Margem;
        var linhas = alunos.Count + 1;
        var fundo = topo + linhas * AlturaDaLinha;
        var traco = new XPen(XColors.Black, 0.5);

        for (var i = 0; i <= linhas; i++)
        {
            grafico.DrawLine(traco, Margem, topo + i * AlturaDaLinha, direita, topo + i * AlturaDaLinha);
        }

        var x = Margem;
        foreach (var coluna in Colunas)
        {
            grafico.DrawLine(traco, x, topo, x, fundo);
            x += coluna;
        }

        grafico.DrawLine(traco, x, topo, x, fundo);
        grafico.DrawLine(traco, direita, topo, direita, fundo);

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
        XGraphics grafico, double y, string numero, string matricula, string nome, string assinatura, bool negrito = false)
    {
        var x = Margem;
        string[] textos = [numero, matricula, nome, assinatura];
        for (var i = 0; i < textos.Length; i++)
        {
            var largura = i < Colunas.Length ? Colunas[i] : LarguraA4 - Margem - x;
            Escrever(grafico, textos[i], 9, new XRect(x + 4, y, largura - 8, AlturaDaLinha), negrito);
            x += largura;
        }
    }

    /// <summary>Alinhado à esquerda; o que não cabe diminui a fonte e, no limite, é cortado.</summary>
    private static void Escrever(XGraphics grafico, string texto, double tamanho, XRect area, bool negrito = false)
    {
        if (texto.Length == 0)
        {
            return;
        }

        var fonte = Fonte(tamanho, negrito);
        while (tamanho > FonteMinima && grafico.MeasureString(texto, fonte).Width > area.Width)
        {
            fonte = Fonte(tamanho -= 0.5, negrito);
        }

        var cabe = texto;
        for (var n = texto.Length - 1; n > 0 && grafico.MeasureString(cabe, fonte).Width > area.Width; n--)
        {
            cabe = texto[..n].TrimEnd() + "…";
        }

        grafico.DrawString(cabe, fonte, XBrushes.Black, area, XStringFormats.CenterLeft);
    }

    private static XFont Fonte(double tamanho, bool negrito = false)
        => new(FontesDejaVu.Familia, tamanho, negrito ? XFontStyleEx.Bold : XFontStyleEx.Regular);

    private static DocumentoGerado Salvar(PdfDocument documento)
    {
        using var saida = new MemoryStream();
        var paginas = documento.PageCount;
        documento.Save(saida, false);
        return new DocumentoGerado(saida.ToArray(), paginas);
    }
}
