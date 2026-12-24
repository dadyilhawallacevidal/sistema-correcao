using System.Globalization;
using System.Text.Json.Serialization;

namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>
/// O desenho de um cartão (contratos <c>desenho-v1</c> e <c>desenho-v2</c>): a fonte única do master impresso, da geometria de leitura e das
/// posições dos campos. Unidade: pontos do master (página A4 a 300 dpi), sempre inteiros.
/// </summary>
public sealed record DocumentoDesenho(
    int VersaoEsquema,
    PaginaDoDesenho Pagina,
    BolhaDoDesenho Bolha,
    IReadOnlyList<ElementoDoDesenho> Elementos)
{
    /// <summary>A leitura aceita a versão 1 (promovida com os padrões) e a 2; a gravação é sempre na 2.</summary>
    public const int VersaoMinima = 1;
    public const int VersaoAtual = 2;

    public static PaginaDoDesenho PaginaA4 { get; } = new(RegrasTemplate.LarguraNormalizada, RegrasTemplate.AlturaPadrao);

    /// <summary>Página em branco: o que o editor abre quando ainda não há desenho.</summary>
    public static DocumentoDesenho Vazio() => new(VersaoAtual, PaginaA4, new BolhaDoDesenho(), []);

    /// <summary>Os <c>imagemId</c> distintos do fundo, da marca d'água e dos componentes <c>Imagem</c>.</summary>
    public IReadOnlyList<Guid> ImagensReferenciadas()
    {
        var doFundo = Pagina.Fundo is { Tipo: TipoDeFundo.Imagem, ImagemId: { } fundo } ? [fundo] : Array.Empty<Guid>();
        var daMarca = Pagina.MarcaDagua is { } marca ? [marca.ImagemId] : Array.Empty<Guid>();
        return [.. doFundo.Concat(daMarca).Concat(Elementos.OfType<ElementoImagem>().Select(i => i.ImagemId)).Distinct()];
    }

    /// <summary>O master sai colorido: texto, bolha ou numeração de cor fora do cinza, fundo, marca d'água ou <c>Imagem</c>.</summary>
    public bool UsaCor()
        => ExigeConferenciaBloqueante()
            || Elementos.Any(e => e switch
            {
                ElementoTexto t => !CorDoDesenho.EhCinza(t.Cor),
                ElementoCaixaDeTexto c => !CorDoDesenho.EhCinza(c.Cor),
                ElementoGradeDeQuestoes g => !CorDoDesenho.EhCinza(g.CorBolha) || !CorDoDesenho.EhCinza(g.CorNumeracao),
                ElementoQuadroDeFlags q => !CorDoDesenho.EhCinza(q.CorBolha),
                ElementoCodigoDeficiencia c => !CorDoDesenho.EhCinza(c.CorBolha),
                _ => false,
            });

    /// <summary>
    /// Com fundo, marca d'água, <c>Imagem</c> ou bolha de outra cor que não a preta, a conferência pelo motor bloqueia a
    /// publicação.
    /// </summary>
    public bool ExigeConferenciaBloqueante()
        => Pagina.Fundo is { Tipo: not TipoDeFundo.Nenhum } || Pagina.MarcaDagua is not null
            || Elementos.OfType<ElementoImagem>().Any()
            || Elementos.Any(e => CorDaBolha(e) is { } cor && cor != CorDoDesenho.Preto);

    /// <summary>A cor dos anéis do componente; nulo quando ele não tem bolhas.</summary>
    public static string? CorDaBolha(ElementoDoDesenho elemento) => elemento switch
    {
        ElementoGradeDeQuestoes g => g.CorBolha,
        ElementoQuadroDeFlags q => q.CorBolha,
        ElementoCodigoDeficiencia c => c.CorBolha,
        _ => null,
    };
}

/// <param name="Fundo">Nulo = sem fundo (o mesmo que o tipo <c>nenhum</c>, que não é gravado).</param>
public sealed record PaginaDoDesenho(int Largura, int Altura, FundoDaPagina? Fundo = null, MarcaDagua? MarcaDagua = null);

public enum TipoDeFundo
{
    [JsonStringEnumMemberName("nenhum")]
    Nenhum,

    [JsonStringEnumMemberName("cor")]
    Cor,

    [JsonStringEnumMemberName("imagem")]
    Imagem,
}

/// <param name="Cor"><c>#rrggbb</c>, só no tipo <c>cor</c>.</param>
/// <param name="ImagemId">Só no tipo <c>imagem</c>.</param>
/// <param name="Opacidade">Só no tipo <c>imagem</c>.</param>
public sealed record FundoDaPagina(TipoDeFundo Tipo, string? Cor = null, Guid? ImagemId = null, double? Opacidade = null)
{
    public const double OpacidadePadrao = 0.3;
    public const double OpacidadeMaxima = 0.5;
}

/// <summary>Ponto da página, em pontos do master.</summary>
public sealed record PontoDaPagina(int X, int Y);

/// <param name="Escala">Porcentagem da largura da página; a altura segue a proporção da imagem.</param>
/// <param name="Rotacao">Graus, no sentido horário.</param>
/// <param name="Centro">Nulo = o centro da página.</param>
public sealed record MarcaDagua(
    Guid ImagemId,
    double Opacidade = MarcaDagua.OpacidadePadrao,
    int Escala = MarcaDagua.EscalaPadrao,
    int Rotacao = 0,
    PontoDaPagina? Centro = null)
{
    public const double OpacidadeMinima = 0.05;
    public const double OpacidadeMaxima = 0.5;
    public const double OpacidadePadrao = 0.15;
    public const int EscalaMinima = 10;
    public const int EscalaMaxima = 100;
    public const int EscalaPadrao = 50;
    public const int RotacaoMaxima = 90;
}

/// <summary>A lista fechada de famílias (D2); os arquivos são os de <c>FontesDejaVu</c>.</summary>
public static class FamiliasDeFonte
{
    public const string Padrao = "DejaVu Sans";

    public static IReadOnlyList<string> Todas { get; } =
        [Padrao, "DejaVu Serif", "DejaVu Sans Mono", "Liberation Sans", "Liberation Serif", "Liberation Mono"];
}

/// <summary>Cores <c>#rrggbb</c> do documento e a luminância relativa (WCAG).</summary>
public static class CorDoDesenho
{
    public const string Preto = "#000000";

    /// <summary>Fundo em cor precisa de luminância relativa a partir daqui (os limiares do motor são absolutos).</summary>
    public const double LuminanciaMinimaDoFundo = 0.85;

    /// <summary>O anel precisa ficar escuro no cinza que o motor lê.</summary>
    public const double LuminanciaMaximaDaBolha = 0.35;

    /// <summary>O cinza do fundo da numeração.</summary>
    public const string CinzaDaNumeracao = "#c8c8c8";

    public static (byte R, byte G, byte B) Canais(string cor)
        => (Canal(cor, 1), Canal(cor, 3), Canal(cor, 5));

    public static bool EhCinza(string cor)
    {
        var (r, g, b) = Canais(cor);
        return r == g && g == b;
    }

    /// <summary>0 = preto, 1 = branco (sRGB linearizado).</summary>
    public static double Luminancia(string cor)
    {
        var (r, g, b) = Canais(cor);
        return (0.2126 * Linear(r)) + (0.7152 * Linear(g)) + (0.0722 * Linear(b));
    }

    /// <summary>Texto quase branco não conta como tinta nas regras nem como estrutura de alinhamento.</summary>
    public static bool Visivel(string cor) => Luminancia(cor) <= LuminanciaMinimaDoFundo;

    private static byte Canal(string cor, int inicio)
        => byte.Parse(cor.AsSpan(inicio, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    private static double Linear(byte valor)
    {
        var c = valor / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}

/// <summary>Raio e espessura do traço de todas as bolhas do cartão.</summary>
public sealed record BolhaDoDesenho(int Raio = BolhaDoDesenho.RaioPadrao, int Espessura = BolhaDoDesenho.EspessuraPadrao)
{
    public const int RaioPadrao = 23;
    public const int RaioMinimo = 14;
    public const int RaioMaximo = 44;
    public const int EspessuraPadrao = 3;
    public const double ProporcaoMinima = 0.06;
    public const double ProporcaoMaxima = 0.25;
}
