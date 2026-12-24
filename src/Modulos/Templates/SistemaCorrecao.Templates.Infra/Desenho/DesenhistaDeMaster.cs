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

    /// <summary>
    /// O fundo da numeração na referência de alinhamento. O scanner em preto e branco apaga o cinza do cartão e o de
    /// tons de cinza o mantém: a referência com o cinza cheio perde o primeiro, sem cinza nenhum perde o segundo.
    /// Calibrado com cartões sintéticos: este nível alinha os dois.
    /// </summary>
    private static readonly SKColor FundoDaNumeracaoNaReferencia = new(0xF4, 0xF4, 0xF4);

    public MasterDesenhado Desenhar(
        DocumentoDesenho documento,
        PerfilDeVersao perfil,
        LogosDoDesenho logos,
        int largura = RegrasTemplate.LarguraNormalizada,
        ImagensDoDesenho? imagens = null)
    {
        var escala = (float)largura / documento.Pagina.Largura;
        var altura = (int)MathF.Round(documento.Pagina.Altura * escala);
        List<AvisoDeLayout> avisos = [];
        // Cada logo e cada imagem são decodificados uma vez, por mais componentes que os usem.
        using var figuras = new Figuras(logos);
        using var imagensDecodificadas = Decodificadas.De(documento, imagens ?? ImagensDoDesenho.Nenhuma, escala);
        var png = Png(
            documento, perfil, figuras, imagensDecodificadas, (largura, altura),
            Cor(CorDoDesenho.CinzaDaNumeracao), avisos);
        // A referência de alinhamento só é gerada na largura do master.
        var referencia = largura == RegrasTemplate.LarguraNormalizada && MudaNaReferencia(documento)
            ? Png(
                ParaReferencia(documento), perfil, figuras, imagensDecodificadas, (largura, altura),
                FundoDaNumeracaoNaReferencia, [])
            : null;
        return new MasterDesenhado(png, largura, altura, avisos, referencia);
    }

    private static byte[] Png(
        DocumentoDesenho documento,
        PerfilDeVersao perfil,
        Figuras figuras,
        Decodificadas imagens,
        (int Largura, int Altura) tamanho,
        SKColor fundoDaNumeracao,
        List<AvisoDeLayout> avisos)
    {
        // Sem cor, o master continua exatamente o da 0.3.0.
        var cores = documento.UsaCor() ? SKColorType.Rgba8888 : SKColorType.Gray8;
        using var bitmap = new SKBitmap(new SKImageInfo(tamanho.Largura, tamanho.Altura, cores, SKAlphaType.Opaque));
        using var tela = new SKCanvas(bitmap);
        tela.Clear(SKColors.White);
        tela.Scale((float)tamanho.Largura / documento.Pagina.Largura);

        Camada(tela, documento, imagens);
        Limpeza(tela, documento, perfil);
        foreach (var elemento in documento.Elementos)
        {
            Desenhar(tela, elemento, documento.Bolha, perfil, figuras, imagens, fundoDaNumeracao, avisos);
        }

        tela.Flush();
        using var imagem = SKImage.FromBitmap(bitmap);
        using var png = imagem.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private static bool MudaNaReferencia(DocumentoDesenho documento)
        => documento.Elementos.Any(e =>
            (DocumentoDesenho.CorDaBolha(e) is { } cor && cor != CorDoDesenho.Preto)
            || e is ElementoGradeDeQuestoes { FundoNumeracao: FundoDaNumeracao.Cinza });

    /// <summary>
    /// O desenho como o alinhamento o compara com o scan: anéis em preto (a tinta colorida chega mais clara em tons de
    /// cinza) e, por <see cref="FundoDaNumeracaoNaReferencia"/>, o fundo da numeração quase branco.
    /// </summary>
    private static DocumentoDesenho ParaReferencia(DocumentoDesenho documento)
        => documento with
        {
            Elementos =
            [
                .. documento.Elementos.Select(e => e switch
                {
                    ElementoGradeDeQuestoes g => g with { CorBolha = CorDoDesenho.Preto },
                    ElementoQuadroDeFlags q => q with { CorBolha = CorDoDesenho.Preto },
                    ElementoCodigoDeficiencia c => c with { CorBolha = CorDoDesenho.Preto },
                    _ => e,
                }),
            ],
        };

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
                    caixas[logo.Id] = [Envolver(Ajustar(new Area(logo.X, logo.Y, logo.Largura, logo.Altura), tamanho))];
                    break;
                case ElementoImagem { ManterProporcao: true } figura when imagens?.De(figura.ImagemId) is { } imagem:
                    caixas[figura.Id] = [Envolver(Ajustar(AreaDe(figura), new SKSizeI(imagem.Largura, imagem.Altura)))];
                    break;
            }
        }

        return caixas;
    }

    public int MedirFundo(DocumentoDesenho documento, ImagensDoDesenho? imagens = null)
    {
        if (!TemCamada(documento))
        {
            return 255;
        }

        var (largura, altura) = (documento.Pagina.Largura, documento.Pagina.Altura);
        using var bitmap = new SKBitmap(new SKImageInfo(largura, altura, SKColorType.Rgba8888, SKAlphaType.Opaque));
        using var tela = new SKCanvas(bitmap);
        tela.Clear(SKColors.White);
        using var decodificadas = Decodificadas.De(documento, imagens ?? ImagensDoDesenho.Nenhuma, escala: 1);
        Camada(tela, documento, decodificadas);
        tela.Flush();
        return Percentil5(bitmap);
    }

    /// <summary>O menor cinza tal que ao menos 5% dos pixels não passam dele (0,299R + 0,587G + 0,114B).</summary>
    private static int Percentil5(SKBitmap bitmap)
    {
        var histograma = new long[256];
        var pixels = bitmap.GetPixelSpan();
        for (var i = 0; i < pixels.Length; i += 4)
        {
            // Em inteiros (milésimos), com meio para cima.
            histograma[((299 * pixels[i]) + (587 * pixels[i + 1]) + (114 * pixels[i + 2]) + 500) / 1000]++;
        }

        var alvo = ((pixels.Length / 4) * 5L + 99) / 100;
        var cinza = 0;
        for (var acumulado = histograma[0]; acumulado < alvo; acumulado += histograma[cinza])
        {
            cinza++;
        }

        return cinza;
    }

    private static bool TemCamada(DocumentoDesenho documento)
        => documento.Pagina.Fundo is { Tipo: not TipoDeFundo.Nenhum } || documento.Pagina.MarcaDagua is not null;

    /// <summary>Fundo e marca d'água; imagem ausente não pinta.</summary>
    private static void Camada(SKCanvas tela, DocumentoDesenho documento, Decodificadas imagens)
    {
        var pagina = documento.Pagina;
        switch (pagina.Fundo)
        {
            case { Tipo: TipoDeFundo.Cor, Cor: { } cor }:
                Preencher(tela, new Caixa(0, 0, pagina.Largura, pagina.Altura), Cor(cor));
                break;
            case { Tipo: TipoDeFundo.Imagem, ImagemId: { } id } fundo when imagens.De(id) is { } figura:
                Pintar(
                    tela, figura, Cobrir(pagina, figura.Width, figura.Height),
                    fundo.Opacidade ?? FundoDaPagina.OpacidadePadrao);
                break;
        }

        if (pagina.MarcaDagua is { } marca && imagens.De(marca.ImagemId) is { } imagem)
        {
            var largura = pagina.Largura * marca.Escala / 100f;
            var altura = largura * imagem.Height / imagem.Width;
            var (x, y) = marca.Centro is { } centro
                ? ((float)centro.X, centro.Y)
                : (pagina.Largura / 2f, pagina.Altura / 2f);
            tela.Save();
            tela.RotateDegrees(marca.Rotacao, x, y);
            Pintar(tela, imagem, SKRect.Create(x - (largura / 2), y - (altura / 2), largura, altura), marca.Opacidade);
            tela.Restore();
        }
    }

    /// <summary>A imagem inteira cobre a página, centrada, cortando o excesso.</summary>
    private static SKRect Cobrir(PaginaDoDesenho pagina, int largura, int altura)
    {
        var escala = Math.Max((float)pagina.Largura / largura, (float)pagina.Altura / altura);
        var (w, h) = (largura * escala, altura * escala);
        return SKRect.Create((pagina.Largura - w) / 2, (pagina.Altura - h) / 2, w, h);
    }

    private static void Pintar(SKCanvas tela, SKImage figura, SKRect destino, double opacidade)
    {
        using var tinta = new SKPaint { Color = SKColors.White.WithAlpha((byte)Math.Round(opacidade * 255)) };
        tela.DrawImage(figura, destino, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear), tinta);
    }

    /// <summary>
    /// Disco branco sob cada bolha (1,6 raio + 8 pontos) e a região do QR: o fundo e a marca nunca chegam onde o motor
    /// lê (os limiares de tinta dele são absolutos).
    /// </summary>
    private static void Limpeza(SKCanvas tela, DocumentoDesenho documento, PerfilDeVersao perfil)
    {
        if (!TemCamada(documento))
        {
            return;
        }

        var raio = (float)((ValidadorDeDesenho.FolgaAteATinta * documento.Bolha.Raio) + 8);
        using var branco = new SKPaint { Color = SKColors.White, IsAntialias = true };
        foreach (var bolha in GeometriaDoDesenho.Bolhas(documento, perfil).Circulos())
        {
            tela.DrawCircle((float)bolha.X + 0.5f, (float)bolha.Y + 0.5f, raio + 0.5f, branco);
        }

        foreach (var qr in documento.Elementos.OfType<ElementoQr>())
        {
            Preencher(tela, new Caixa(qr.X, qr.Y, qr.Largura, qr.Altura), SKColors.White);
        }
    }

    private static Area AreaDe(ElementoImagem imagem) => new(imagem.X, imagem.Y, imagem.Largura, imagem.Altura);

    private static void Desenhar(
        SKCanvas tela,
        ElementoDoDesenho elemento,
        BolhaDoDesenho bolha,
        PerfilDeVersao perfil,
        Figuras figuras,
        Decodificadas imagens,
        SKColor fundoDaNumeracao,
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
            case ElementoImagem figura:
                Imagem(tela, figura, imagens.De(figura.ImagemId));
                break;
            case ElementoGradeDeQuestoes grade:
                Grade(tela, grade, bolha, fundoDaNumeracao);
                break;
            case ElementoQuadroDeFlags quadro:
                Quadro(tela, quadro, bolha);
                break;
            case ElementoCodigoDeficiencia codigo:
                foreach (var b in GeometriaDoDesenho.BolhasDoCodigo(codigo, perfil))
                {
                    Anel(tela, b.X, b.Y, bolha, Cor(codigo.CorBolha));
                    if (codigo.Rotulos)
                    {
                        LetraNaBolha(tela, b.Letra, b.X, b.Y, bolha.Raio);
                    }
                }

                break;
        }
    }

    private static void Grade(
        SKCanvas tela, ElementoGradeDeQuestoes grade, BolhaDoDesenho bolha, SKColor fundoDaNumeracao)
    {
        var raio = bolha.Raio;
        var (corBolha, corNumeracao) = (Cor(grade.CorBolha), Cor(grade.CorNumeracao));
        if (grade.FundoNumeracao == FundoDaNumeracao.Cinza)
        {
            foreach (var fundo in CaixasDeTinta.FundosDaNumeracao(grade, raio))
            {
                Preencher(tela, fundo, fundoDaNumeracao);
            }
        }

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
                    corNumeracao);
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

            Anel(tela, b.X, b.Y, bolha, corBolha);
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
            Anel(tela, b.X, b.Y, bolha, Cor(quadro.CorBolha));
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

    private static void Anel(SKCanvas tela, int x, int y, BolhaDoDesenho bolha, SKColor cor)
    {
        using var traco = new SKPaint
        {
            Color = cor,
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
        var area = new Area(logo.X, logo.Y, logo.Largura, logo.Altura);
        if (figura is null)
        {
            // Sem logo (só na prévia do rascunho; renderizar o recusa): caixa vazia.
            Contorno(tela, area, 2, Cinza);
            return;
        }

        tela.DrawImage(
            figura, Ajustar(area, new SKSizeI(figura.Width, figura.Height)),
            new SKSamplingOptions(SKCubicResampler.Mitchell));
    }

    private static void Imagem(SKCanvas tela, ElementoImagem elemento, SKImage? figura)
    {
        var area = AreaDe(elemento);
        if (figura is null)
        {
            Contorno(tela, area, 2, Cinza);
            return;
        }

        var destino = elemento.ManterProporcao
            ? Ajustar(area, new SKSizeI(figura.Width, figura.Height))
            : Retangulo(Caixa.Da(area));
        Pintar(tela, figura, destino, elemento.Opacidade);
    }

    /// <summary>A figura inteira, sem distorção, centrada na área.</summary>
    private static SKRect Ajustar(Area area, SKSizeI imagem)
    {
        var escala = Math.Min((float)area.Largura / imagem.Width, (float)area.Altura / imagem.Height);
        var (largura, altura) = (imagem.Width * escala, imagem.Height * escala);
        var x = area.X + ((area.Largura - largura) / 2);
        var y = area.Y + ((area.Altura - altura) / 2);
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

    /// <summary>
    /// As imagens do repositório decodificadas uma vez cada, já reduzidas ao maior tamanho em que aparecem.
    /// </summary>
    private sealed class Decodificadas : IDisposable
    {
        private readonly Dictionary<Guid, SKImage> _figuras = [];

        public static Decodificadas De(DocumentoDesenho documento, ImagensDoDesenho imagens, float escala)
        {
            var decodificadas = new Decodificadas();
            var pagina = documento.Pagina;
            foreach (var id in documento.ImagensReferenciadas())
            {
                if (imagens.De(id) is not { } imagem)
                {
                    continue;
                }

                var alvo = new SKSizeI(0, 0);
                void Precisa(float largura, float altura)
                    => alvo = new SKSizeI(
                        Math.Max(alvo.Width, (int)MathF.Ceiling(largura * escala)),
                        Math.Max(alvo.Height, (int)MathF.Ceiling(altura * escala)));

                if (pagina.Fundo is { Tipo: TipoDeFundo.Imagem } fundo && fundo.ImagemId == id)
                {
                    var cobre = Cobrir(pagina, imagem.Largura, imagem.Altura);
                    Precisa(cobre.Width, cobre.Height);
                }

                if (pagina.MarcaDagua is { } marca && marca.ImagemId == id)
                {
                    var largura = pagina.Largura * marca.Escala / 100f;
                    Precisa(largura, largura * imagem.Altura / imagem.Largura);
                }

                foreach (var elemento in documento.Elementos.OfType<ElementoImagem>().Where(e => e.ImagemId == id))
                {
                    Precisa(elemento.Largura, elemento.Altura);
                }

                using var bitmap = LogoHelper.Reduzida(imagem.Conteudo, alvo);
                if (bitmap is not null)
                {
                    decodificadas._figuras[id] = SKImage.FromBitmap(bitmap);
                }
            }

            return decodificadas;
        }

        public SKImage? De(Guid imagemId) => _figuras.GetValueOrDefault(imagemId);

        public void Dispose()
        {
            foreach (var figura in _figuras.Values)
            {
                figura.Dispose();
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
