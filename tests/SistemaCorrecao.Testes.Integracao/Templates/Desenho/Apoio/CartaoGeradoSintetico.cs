using OmrEngine.Contracts;
using PDFtoImage;
using SkiaSharp;

// PDFtoImage declara plataformas suportadas; os testes rodam em desktop e servidor.
#pragma warning disable CA1416

namespace SistemaCorrecao.Testes.Integracao.Templates.Desenho.Apoio;

/// <summary>Preenche o cartão que o sistema gerou, como o aluno faria, e devolve o "digitalizado".</summary>
internal static class CartaoGeradoSintetico
{
    private const int Dpi = 200;

    /// <param name="pdf">O PDF de cartões gerado pelo sistema.</param>
    /// <param name="layout">A geometria publicada, no espaço do master.</param>
    /// <param name="marcas">Questão → letras pintadas.</param>
    /// <param name="flags">Campos do quadro pintados.</param>
    /// <returns>Um PDF com a primeira página preenchida, a 200 dpi e em tons de cinza.</returns>
    public static byte[] Preencher(
        byte[] pdf, TemplateLayout layout, IReadOnlyDictionary<int, string> marcas, params string[] flags)
    {
        using var pagina = Conversion.ToImage(pdf, page: 0, options: new RenderOptions(Dpi: Dpi, Grayscale: true));
        var escala = (float)pagina.Width / layout.LarguraMaster;
        using (var tela = new SKCanvas(pagina))
        {
            using var caneta = new SKPaint { Color = SKColors.Black, IsAntialias = true };
            void Pintar(BolhaLayout bolha)
                => tela.DrawCircle((float)bolha.X * escala, (float)bolha.Y * escala, (float)bolha.Raio * escala, caneta);

            foreach (var (numero, letras) in marcas)
            {
                var questao = layout.Questoes.Single(q => q.Numero == numero);
                foreach (var letra in letras)
                {
                    Pintar(questao.Alternativas.Single(b => b.Letra == letra));
                }
            }

            foreach (var flag in flags)
            {
                Pintar(layout.Flags[flag]);
            }
        }

        using var saida = new MemoryStream();
        using (var documento = SKDocument.CreatePdf(saida))
        {
            var (largura, altura) = (pagina.Width * 72f / Dpi, pagina.Height * 72f / Dpi);
            var tela = documento.BeginPage(largura, altura);
            using var imagem = SKImage.FromBitmap(pagina);
            tela.DrawImage(imagem, new SKRect(0, 0, largura, altura), new SKSamplingOptions(SKFilterMode.Linear));
            documento.EndPage();
            documento.Close();
        }

        return saida.ToArray();
    }
}
