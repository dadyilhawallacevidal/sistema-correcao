using SistemaCorrecao.Comum.Fontes;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SkiaSharp;

namespace SistemaCorrecao.Templates.Infra.Desenho;

/// <summary>
/// O master do desenho em SkiaSharp, com as caixas dos contratos <c>desenho-v1</c> e <c>desenho-v2</c>: em tons de cinza,
/// ou colorido quando o desenho usa cor. Sem estado.
/// </summary>
/// <remarks>
/// Coordenadas em pontos do master, na convenção de pixel do motor: o ponto (x, y) é o centro do pixel x, y. O anel
/// é desenhado em <c>(x + ½, y + ½)</c> com borda externa em <c>R + ½</c> e traço para dentro, o que cobre exatamente
/// os pixels de <c>x − R</c> a <c>x + R</c>; a detecção devolve o mesmo centro.
/// </remarks>
public sealed class DesenhistaDeMaster : IDesenhistaDeMaster
{
    private const float PontosPorPt = 300f / 72f;
    private const int MargemDoTexto = 24;
    private const float Entrelinha = 1.2f;

    private static readonly SKColor Cinza = new(0x80, 0x80, 0x80);
    private static readonly SKColor CinzaDaLetra = new(0xAA, 0xAA, 0xAA);

    public MasterDesenhado Desenhar(
        DocumentoDesenho documento,
        PerfilDeVersao perfil,
        LogosDoDesenho logos,
        int largura = RegrasTemplate.LarguraNormalizada,
        ImagensDoDesenho? imagens = null)
    {
        var escala = (float)largura / documento.Pagina.Largura;
        var altura = (int)MathF.Round(documento.Pagina.Altura * escala);
        // Sem cor, o master continua exatamente o da 0.3.0.
        var cores = documento.UsaCor() ? SKColorType.Rgba8888 : SKColorType.Gray8;
        using var bitmap = new SKBitmap(new SKImageInfo(largura, altura, cores, SKAlphaType.Opaque));
        using var tela = new SKCanvas(bitmap);
        tela.Clear(SKColors.White);
        tela.Scale(escala);

        List<AvisoDeLayout> avisos = [];
        // Cada logo é decodificado uma vez, por mais componentes que o usem.
        using var figuras = new Figuras(logos);
        foreach (var elemento in documento.Elementos)
        {
            Desenhar(tela, elemento, documento.Bolha, perfil, figuras, avisos);
        }

        tela.Flush();
        using var imagem = SKImage.FromBitmap(bitmap);
        using var png = imagem.Encode(SKEncodedImageFormat.Png, 100);
        return new MasterDesenhado(png.ToArray(), largura, altura, avisos);
    }

    public IReadOnlyDictionary<string, IReadOnlyList<Area>> MedirTextos(
        DocumentoDesenho documento, LogosDoDesenho? logos = null, ImagensDoDesenho? imagens = null)
    {
        Dictionary<string, IReadOnlyList<Area>> caixas = new(StringComparer.Ordinal);
        foreach (var elemento in documento.Elementos)
        {
            switch (elemento)
            {
                case ElementoTexto t:
                    caixas[t.Id] = Medir(Bloco.De(t));
                    break;
                case ElementoCaixaDeTexto t:
                    caixas[t.Id] = Medir(Bloco.De(t));
                    break;
                case ElementoLogo logo when logos?.De(logo.Dono) is { } imagem
                    && LogoHelper.Dimensoes(imagem.Conteudo) is { } tamanho:
                    caixas[logo.Id] = [Envolver(Ajustar(logo, tamanho))];
                    break;
            }
        }

        return caixas;
    }

    private static void Desenhar(
        SKCanvas tela,
        ElementoDoDesenho elemento,
        BolhaDoDesenho bolha,
        PerfilDeVersao perfil,
        Figuras figuras,
        List<AvisoDeLayout> avisos)
    {
        switch (elemento)
        {
            case ElementoRetangulo r:
                if (r.Preenchimento == PreenchimentoDoRetangulo.Cinza)
                {
                    Preencher(tela, new Caixa(r.X, r.Y, r.Largura, r.Altura), Cinza);
                }

                Contorno(tela, new Area(r.X, r.Y, r.Largura, r.Altura), r.Espessura);
                break;
            case ElementoCaixaDeTexto c:
                if (c.Espessura > 0)
                {
                    Contorno(tela, new Area(c.X, c.Y, c.Largura, c.Altura), c.Espessura);
                }

                Texto(tela, Bloco.De(c), c.Id, avisos);
                break;
            case ElementoTexto t:
                Texto(tela, Bloco.De(t), t.Id, avisos);
                break;
            case ElementoLinha l:
                Preencher(tela, new Caixa(l.X, l.Y, l.Largura, l.Altura), SKColors.Black);
                break;
            case ElementoLogo logo:
                Logo(tela, logo, figuras.De(logo.Dono));
                break;
            case ElementoGradeDeQuestoes grade:
                Grade(tela, grade, bolha);
                break;
            case ElementoQuadroDeFlags quadro:
                Quadro(tela, quadro, bolha);
                break;
            case ElementoCodigoDeficiencia codigo:
                foreach (var b in GeometriaDoDesenho.BolhasDoCodigo(codigo, perfil))
                {
                    Anel(tela, b.X, b.Y, bolha);
                    if (codigo.Rotulos)
                    {
                        LetraNaBolha(tela, b.Letra, b.X, b.Y, bolha.Raio);
                    }
                }

                break;
        }
    }

    private static void Grade(SKCanvas tela, ElementoGradeDeQuestoes grade, BolhaDoDesenho bolha)
    {
        var raio = bolha.Raio;
        foreach (var b in GeometriaDoDesenho.BolhasDaGrade(grade))
        {
            var letra = (char)('A' + b.Alternativa);
            if (grade.Numeracao && b.Alternativa == 0)
            {
                NaCaixa(
                    tela,
                    b.Numero.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    CaixasDeTinta.Numero(b.X, b.Y, raio),
                    AlinhamentoDoTexto.Direita,
                    1.2f * raio,
                    SKColors.Black);
            }

            if (grade.CabecalhoDeLetras && b.Linha == 0)
            {
                NaCaixa(
                    tela,
                    letra.ToString(),
                    CaixasDeTinta.LetraDoCabecalho(b.X, b.Y, raio),
                    AlinhamentoDoTexto.Centro,
                    1.2f * raio,
                    SKColors.Black);
            }

            Anel(tela, b.X, b.Y, bolha);
            if (grade.LetraNaBolha)
            {
                LetraNaBolha(tela, letra, b.X, b.Y, raio);
            }
        }
    }

    private static void Quadro(SKCanvas tela, ElementoQuadroDeFlags quadro, BolhaDoDesenho bolha)
    {
        foreach (var b in GeometriaDoDesenho.BolhasDoQuadro(quadro))
        {
            Anel(tela, b.X, b.Y, bolha);
            if (!string.IsNullOrWhiteSpace(b.Item.Rotulo))
            {
                NaCaixa(
                    tela,
                    b.Item.Rotulo,
                    CaixasDeTinta.Rotulo(b.X, b.Y, bolha.Raio, quadro.LarguraRotulo),
                    AlinhamentoDoTexto.Esquerda,
                    1.1f * bolha.Raio,
                    SKColors.Black);
            }
        }
    }

    private static void Anel(SKCanvas tela, int x, int y, BolhaDoDesenho bolha)
    {
        using var traco = new SKPaint
        {
            Color = SKColors.Black,
            IsAntialias = true,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = bolha.Espessura,
        };
        tela.DrawCircle(x + 0.5f, y + 0.5f, bolha.Raio + 0.5f - (bolha.Espessura / 2f), traco);
    }

    private static void LetraNaBolha(SKCanvas tela, char letra, int x, int y, int raio)
        => NaCaixa(
            tela,
            letra.ToString(),
            CaixasDeTinta.LetraNaBolha(x + 0.5, y + 0.5, raio),
            AlinhamentoDoTexto.Centro,
            0.9f * raio,
            CinzaDaLetra);

    /// <summary>Uma linha numa caixa fixa, reduzida até caber e centrada na vertical pela altura das maiúsculas.</summary>
    private static void NaCaixa(
        SKCanvas tela, string texto, Caixa caixa, AlinhamentoDoTexto alinhamento, float tamanho, SKColor cor)
    {
        using var fonte = Fonte(negrito: false, tamanho);
        var medida = fonte.MeasureText(texto);
        if (medida > caixa.Largura)
        {
            fonte.Size *= (float)(caixa.Largura / medida);
        }

        medida = fonte.MeasureText(texto, out var limites);
        var x = alinhamento switch
        {
            AlinhamentoDoTexto.Direita => (float)caixa.Direita - limites.Right,
            AlinhamentoDoTexto.Centro => (float)(caixa.X + (caixa.Largura / 2)) - limites.MidX,
            _ => (float)caixa.X,
        };
        var linhaDeBase = (float)(caixa.Y + (caixa.Altura / 2)) + (fonte.Metrics.CapHeight / 2);
        using var tinta = new SKPaint { Color = cor, IsAntialias = true };
        tela.Save();
        tela.ClipRect(Retangulo(caixa));
        tela.DrawText(texto, x, linhaDeBase, SKTextAlign.Left, fonte, tinta);
        tela.Restore();
    }

    private static void Texto(SKCanvas tela, Bloco bloco, string id, List<AvisoDeLayout> avisos)
    {
        using var fonte = Fonte(bloco);
        var (linhas, cortado) = Compor(bloco, fonte);
        var cor = Cor(bloco.Cor);
        using var tinta = new SKPaint { Color = cor, IsAntialias = true };
        tela.Save();
        tela.ClipRect(Retangulo(new Caixa(bloco.Area.X, bloco.Area.Y, bloco.Area.Largura, bloco.Area.Altura)));
        foreach (var linha in linhas)
        {
            tela.DrawText(linha.Texto, linha.X, linha.LinhaDeBase, SKTextAlign.Left, fonte, tinta);
            if (bloco.Sublinhado)
            {
                using var traco = new SKPaint { Color = cor, IsAntialias = true, Style = SKPaintStyle.Fill };
                tela.DrawRect(Sublinhado(fonte, linha), traco);
            }
        }

        tela.Restore();
        if (cortado)
        {
            avisos.Add(new AvisoDeLayout(
                CodigosDeAviso.TextoCortado, "O texto não coube na caixa e foi cortado.", id, bloco.Area.X, bloco.Area.Y));
        }
    }

    private static IReadOnlyList<Area> Medir(Bloco bloco)
    {
        using var fonte = Fonte(bloco);
        var limite = new SKRect(bloco.Area.X, bloco.Area.Y, bloco.Area.Direita, bloco.Area.Base);
        List<Area> caixas = [];
        foreach (var linha in Compor(bloco, fonte).Linhas)
        {
            fonte.MeasureText(linha.Texto, out var glifos);
            glifos.Offset(linha.X, linha.LinhaDeBase);
            if (bloco.Sublinhado)
            {
                glifos.Union(Sublinhado(fonte, linha));
            }

            if (glifos.IntersectsWith(limite))
            {
                glifos.Intersect(limite);
                caixas.Add(Envolver(glifos));
            }
        }

        return caixas;
    }

    /// <summary>O traço do sublinhado, da largura da linha (na falta das medidas da fonte, 6% do corpo).</summary>
    private static SKRect Sublinhado(SKFont fonte, Linha linha)
    {
        var metricas = fonte.Metrics;
        var espessura = metricas.UnderlineThickness is > 0 and var t ? t : 0.06f * fonte.Size;
        var topo = linha.LinhaDeBase + (metricas.UnderlinePosition is > 0 and var p ? p : espessura);
        return new SKRect(linha.X, topo, linha.X + fonte.MeasureText(linha.Texto), topo + espessura);
    }

    /// <summary>Quebra por palavra e posiciona as linhas que cabem na altura.</summary>
    private static (IReadOnlyList<Linha> Linhas, bool Cortado) Compor(Bloco bloco, SKFont fonte)
    {
        var largura = bloco.Area.Largura - (2 * MargemDoTexto);
        var altura = bloco.Area.Altura - (2 * MargemDoTexto);
        var passo = Entrelinha * fonte.Size;
        var metricas = fonte.Metrics;
        List<Linha> linhas = [];
        var cortado = false;
        var indice = 0;
        foreach (var texto in Quebrar(bloco.Texto, fonte, largura))
        {
            if ((indice + 1) * passo > altura + 0.5f)
            {
                cortado |= !string.IsNullOrWhiteSpace(texto);
                indice++;
                continue;
            }

            if (!string.IsNullOrWhiteSpace(texto))
            {
                var medida = fonte.MeasureText(texto);
                cortado |= medida > largura;
                var x = bloco.Alinhamento switch
                {
                    AlinhamentoDoTexto.Centro => bloco.Area.X + MargemDoTexto + ((largura - medida) / 2),
                    AlinhamentoDoTexto.Direita => bloco.Area.X + MargemDoTexto + largura - medida,
                    _ => bloco.Area.X + MargemDoTexto,
                };
                var topo = bloco.Area.Y + MargemDoTexto + (indice * passo);
                var linhaDeBase = topo + ((passo - (metricas.Descent - metricas.Ascent)) / 2) - metricas.Ascent;
                linhas.Add(new Linha(texto, x, linhaDeBase));
            }

            indice++;
        }

        return (linhas, cortado);
    }

    private static IEnumerable<string> Quebrar(string texto, SKFont fonte, float largura)
    {
        foreach (var paragrafo in texto.ReplaceLineEndings("\n").Split('\n'))
        {
            var atual = string.Empty;
            foreach (var palavra in paragrafo.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidata = atual.Length == 0 ? palavra : $"{atual} {palavra}";
                if (atual.Length > 0 && fonte.MeasureText(candidata) > largura)
                {
                    yield return atual;
                    atual = palavra;
                }
                else
                {
                    atual = candidata;
                }
            }

            yield return atual;
        }
    }

    private static void Logo(SKCanvas tela, ElementoLogo logo, SKImage? figura)
    {
        if (figura is null)
        {
            // Sem logo (só na prévia do rascunho; renderizar o recusa): caixa vazia.
            Contorno(tela, new Area(logo.X, logo.Y, logo.Largura, logo.Altura), 2, Cinza);
            return;
        }

        tela.DrawImage(
            figura, Ajustar(logo, new SKSizeI(figura.Width, figura.Height)),
            new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    /// <summary>O logo inteiro, sem distorção, centrado na caixa do elemento.</summary>
    private static SKRect Ajustar(ElementoLogo logo, SKSizeI imagem)
    {
        var escala = Math.Min((float)logo.Largura / imagem.Width, (float)logo.Altura / imagem.Height);
        var (largura, altura) = (imagem.Width * escala, imagem.Height * escala);
        var x = logo.X + ((logo.Largura - largura) / 2);
        var y = logo.Y + ((logo.Altura - altura) / 2);
        return new SKRect(x, y, x + largura, y + altura);
    }

    private static void Contorno(SKCanvas tela, Area area, int espessura, SKColor? cor = null)
    {
        foreach (var faixa in CaixasDeTinta.Contorno(area, espessura))
        {
            Preencher(tela, faixa, cor ?? SKColors.Black);
        }
    }

    /// <summary>Retângulo sem suavização: coordenadas inteiras cobrem exatamente os pixels da caixa.</summary>
    private static void Preencher(SKCanvas tela, Caixa caixa, SKColor cor)
    {
        using var tinta = new SKPaint { Color = cor, IsAntialias = false, Style = SKPaintStyle.Fill };
        tela.DrawRect(Retangulo(caixa), tinta);
    }

    private static SKRect Retangulo(Caixa caixa)
        => new((float)caixa.X, (float)caixa.Y, (float)caixa.Direita, (float)caixa.Base);

    private static Area Envolver(SKRect caixa)
    {
        var (x, y) = ((int)MathF.Floor(caixa.Left), (int)MathF.Floor(caixa.Top));
        return new Area(x, y, (int)MathF.Ceiling(caixa.Right) - x, (int)MathF.Ceiling(caixa.Bottom) - y);
    }

    private static SKFont Fonte(bool negrito, float tamanho) => Fonte(FontesDejaVu.Obter(negrito), tamanho);

    private static SKFont Fonte(Bloco bloco)
        => Fonte(FontesDejaVu.Obter(bloco.Familia, bloco.Negrito, bloco.Italico), bloco.Tamanho * PontosPorPt);

    private static SKFont Fonte(SKTypeface tipo, float tamanho)
        => new(tipo, tamanho) { Subpixel = true, Hinting = SKFontHinting.None };

    private static SKColor Cor(string cor)
    {
        var (r, g, b) = CorDoDesenho.Canais(cor);
        return new SKColor(r, g, b);
    }

    /// <summary>Os logos decodificados de um desenho, por dono.</summary>
    private sealed class Figuras(LogosDoDesenho logos) : IDisposable
    {
        private readonly Dictionary<DonoDoLogo, SKImage?> _figuras = [];

        public SKImage? De(DonoDoLogo dono)
        {
            if (!_figuras.TryGetValue(dono, out var figura))
            {
                using var bitmap = logos.De(dono) is { } logo ? LogoHelper.Decodificar(logo.Conteudo) : null;
                _figuras[dono] = figura = bitmap is null ? null : SKImage.FromBitmap(bitmap);
            }

            return figura;
        }

        public void Dispose()
        {
            foreach (var figura in _figuras.Values)
            {
                figura?.Dispose();
            }
        }
    }

    private sealed record Linha(string Texto, float X, float LinhaDeBase);

    private sealed record Bloco(
        Area Area,
        string Texto,
        int Tamanho,
        bool Negrito,
        AlinhamentoDoTexto Alinhamento,
        string Familia,
        bool Italico,
        bool Sublinhado,
        string Cor)
    {
        public static Bloco De(ElementoTexto t)
            => new(
                new Area(t.X, t.Y, t.Largura, t.Altura), t.Texto, t.TamanhoFonte, t.Negrito, t.Alinhamento,
                t.Familia, t.Italico, t.Sublinhado, t.Cor);

        public static Bloco De(ElementoCaixaDeTexto t)
            => new(
                new Area(t.X, t.Y, t.Largura, t.Altura), t.Texto, t.TamanhoFonte, t.Negrito, t.Alinhamento,
                t.Familia, t.Italico, t.Sublinhado, t.Cor);
    }
}
