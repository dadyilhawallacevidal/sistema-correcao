using SistemaCorrecao.Comum.Fontes;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using SkiaSharp;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Uma linha de texto impressa no master sintético, com a base em <paramref name="Base"/>.</summary>
internal sealed record TextoImpresso(string Texto, string Familia, int Pontos, int X, int Base);

/// <summary>Um master "enviado como arquivo": o cartão com as bolhas e o conteúdo que o conversor não conhece.</summary>
internal sealed record MasterEnviadoSintetico(byte[] Png, DocumentoDesenho Convertido, GeometriaGerada Geometria)
{
    public static readonly Area[] Logos = [new(800, 600, 300, 220), new(1250, 610, 200, 200)];
    public static readonly Area[] Retangulos = [new(1500, 880, 600, 300), new(1580, 1600, 550, 500)];
    public static readonly Area[] Linhas = [new(200, 1420, 2080, 5), new(2250, 900, 6, 1300), new(200, 3300, 2080, 8)];

    /// <summary>10 linhas, de 10 a 14 pt, em DejaVu Sans e Liberation Sans (SC-003).</summary>
    public static readonly TextoImpresso[] Textos =
    [
        .. new[]
        {
            "Preencha completamente o círculo da resposta",
            "Use caneta esferográfica azul ou preta",
            "Não rasure e não dobre este cartão",
            "Avaliação diagnóstica de matemática",
            "Secretaria municipal de educação",
            "Confira os seus dados antes de começar",
            "Cada questão tem apenas uma alternativa",
            "O tempo de prova é de três horas",
            "Entregue o cartão ao professor",
            "Boa prova e muito sucesso",
        }.Select((texto, i) => new TextoImpresso(
            texto, i % 2 == 0 ? FamiliasDeFonte.Padrao : "Liberation Sans", 10 + (i % 5), 300, 2560 + (i * 70))),
    ];

    public static MasterEnviadoSintetico Criar(
        Action<SKCanvas>? extras = null, bool conteudo = true, params ElementoDoDesenho[] elementos)
    {
        var origem = elementos.Length > 0
            ? DesenhosDeTeste.Documento(elementos)
            : DesenhosDeTeste.Documento(DesenhosDeTeste.Qr(), DesenhosDeTeste.Grade(), DesenhosDeTeste.Flags());
        var perfil = DesenhosDeTeste.Template().PerfilEfetivo();
        var geometria = GeometriaDoDesenho.Bolhas(origem, perfil);
        using var cartao = SKBitmap.Decode(
            new DesenhistaDeMaster().Desenhar(origem, perfil, LogosDoDesenho.Nenhum).Png);
        using var bitmap = new SKBitmap(
            new SKImageInfo(cartao.Width, cartao.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using (var tela = new SKCanvas(bitmap))
        {
            tela.Clear(SKColors.White);
            tela.DrawBitmap(cartao, 0, 0, SKSamplingOptions.Default);
            QrDeMentira(tela, geometria.Qr);
            if (conteudo)
            {
                Conteudo(tela);
            }

            extras?.Invoke(tela);
        }

        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return new MasterEnviadoSintetico(
            png.ToArray(), ConversorDeLayout.Converter(geometria, [], estrutura: false), geometria);
    }

    public static void Escrever(SKCanvas tela, TextoImpresso texto)
    {
        using var fonte = new SKFont(
            FontesDejaVu.Obter(texto.Familia, negrito: false, italico: false), texto.Pontos * 300f / 72f);
        using var tinta = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        tela.DrawText(texto.Texto, texto.X, texto.Base, SKTextAlign.Left, fonte, tinta);
    }

    private static void QrDeMentira(SKCanvas tela, Area qr)
    {
        using var preto = new SKPaint { Color = SKColors.Black };
        for (var i = 0; i < 9; i++)
        {
            for (var j = i % 2; j < 9; j += 2)
            {
                tela.DrawRect(qr.X + 45 + (i * 50), qr.Y + 45 + (j * 50), 50, 50, preto);
            }
        }
    }

    private static void Conteudo(SKCanvas tela)
    {
        // Dois logos coloridos: um disco azul com um quadrado branco e um bloco laranja com um triângulo escuro.
        using var azul = new SKPaint { Color = new SKColor(0x10, 0x40, 0xA0), IsAntialias = true };
        using var laranja = new SKPaint { Color = new SKColor(0xF0, 0x80, 0x10) };
        using var branco = new SKPaint { Color = SKColors.White };
        var (a, b) = (Logos[0], Logos[1]);
        tela.DrawOval(SKRect.Create(a.X, a.Y, a.Largura, a.Altura), azul);
        tela.DrawRect(a.X + 100, a.Y + 80, 100, 60, branco);
        tela.DrawRect(b.X, b.Y, b.Largura, b.Altura, laranja);
        using var triangulo = new SKPathBuilder();
        triangulo.MoveTo(b.X + 100, b.Y + 30);
        triangulo.LineTo(b.X + 170, b.Y + 170);
        triangulo.LineTo(b.X + 30, b.Y + 170);
        triangulo.Close();
        using var caminho = triangulo.Detach();
        tela.DrawPath(caminho, azul);

        using var traco = new SKPaint { Color = SKColors.Black, Style = SKPaintStyle.Stroke, StrokeWidth = 4 };
        foreach (var r in Retangulos)
        {
            tela.DrawRect(r.X + 2, r.Y + 2, r.Largura - 4, r.Altura - 4, traco);
        }

        using var cheio = new SKPaint { Color = SKColors.Black };
        foreach (var l in Linhas)
        {
            tela.DrawRect(l.X, l.Y, l.Largura, l.Altura, cheio);
        }

        foreach (var texto in Textos)
        {
            Escrever(tela, texto);
        }
    }
}
