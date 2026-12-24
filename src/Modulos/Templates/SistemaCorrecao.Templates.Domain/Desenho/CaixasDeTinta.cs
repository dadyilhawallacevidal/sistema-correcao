namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>Retângulo em pontos do master, com frações (as caixas de tinta são proporcionais ao raio).</summary>
public readonly record struct Caixa(double X, double Y, double Largura, double Altura)
{
    public double Direita => X + Largura;

    public double Base => Y + Altura;

    public static Caixa Da(Area area) => new(area.X, area.Y, area.Largura, area.Altura);

    public double DistanciaAte(double x, double y)
    {
        var dx = Math.Max(Math.Max(X - x, x - Direita), 0);
        var dy = Math.Max(Math.Max(Y - y, y - Base), 0);
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    public bool Sobrepoe(Caixa outra) => X < outra.Direita && outra.X < Direita && Y < outra.Base && outra.Y < Base;

    public bool DentroDe(Caixa externa)
        => X >= externa.X && Y >= externa.Y && Direita <= externa.Direita && Base <= externa.Base;
}

/// <summary>Uma parte impressa de um componente (as bolhas ficam à parte).</summary>
/// <param name="FundoDaNumeracao">
/// A faixa cinza atrás dos números: chega mais perto da bolha que o resto da tinta
/// (<see cref="CaixasDeTinta.DistanciaDoFundoDaNumeracao"/>), porque o cinza claro não se confunde com marca.
/// </param>
public readonly record struct TintaDoElemento(string ElementoId, Caixa Caixa, bool FundoDaNumeracao = false);

/// <summary>
/// As caixas de tinta do contrato <c>desenho-v1</c>: as fixas da grade, flags e código e as dos demais componentes.
/// São as mesmas usadas pelo desenho no servidor, pelo editor e pelas regras.
/// </summary>
public static class CaixasDeTinta
{
    /// <summary>A borda direita do fundo da numeração fica a tantos raios do centro da primeira bolha.</summary>
    public const double DistanciaDoFundoDaNumeracao = 1.2;

    /// <summary>
    /// O fundo cinza da numeração, um retângulo por coluna: da borda esquerda dos números a <c>cx − 1,2R</c>, com meio
    /// passo de questão acima da primeira linha e abaixo da última.
    /// </summary>
    public static IEnumerable<Caixa> FundosDaNumeracao(ElementoGradeDeQuestoes grade, int raio)
        => GeometriaDoDesenho.BolhasDaGrade(grade)
            .Where(b => b.Alternativa == 0)
            .GroupBy(b => b.Coluna)
            .Select(coluna =>
            {
                var (primeira, ultima) = (coluna.Min(b => b.Y), coluna.Max(b => b.Y));
                var esquerda = Numero(coluna.First().X, primeira, raio).X;
                var direita = coluna.First().X - (DistanciaDoFundoDaNumeracao * raio);
                var sobra = 0.5 * grade.PassoQuestao;
                return new Caixa(esquerda, primeira - sobra, direita - esquerda, ultima - primeira + (2 * sobra));
            });

    /// <summary>Número da questão: 3,2R × 1,2R, borda direita em <c>cx − 1,7R</c>, centrado na vertical.</summary>
    public static Caixa Numero(double cx, double cy, double raio)
        => new(cx - (1.7 * raio) - (3.2 * raio), cy - (0.6 * raio), 3.2 * raio, 1.2 * raio);

    /// <summary>Letra do cabeçalho: 1,6R × 1,2R, centrada em <c>cx</c>, borda inferior em <c>cy − 1,7R</c> da 1ª linha.</summary>
    public static Caixa LetraDoCabecalho(double cx, double cyPrimeiraLinha, double raio)
        => new(cx - (0.8 * raio), cyPrimeiraLinha - (1.7 * raio) - (1.2 * raio), 1.6 * raio, 1.2 * raio);

    /// <summary>Rótulo de flag: largura própria × 1,4R, borda esquerda em <c>cx + 1,7R</c>, centrado na vertical.</summary>
    public static Caixa Rotulo(double cx, double cy, double raio, int largura)
        => new(cx + (1.7 * raio), cy - (0.7 * raio), largura, 1.4 * raio);

    /// <summary>Letra dentro da bolha (altura 0,9R, centrada); não conta como tinta nas regras.</summary>
    public static Caixa LetraNaBolha(double cx, double cy, double raio)
        => new(cx - (0.7 * raio), cy - (0.45 * raio), 1.4 * raio, 0.9 * raio);

    /// <summary>As faixas do traço, desenhado para dentro da caixa.</summary>
    public static IReadOnlyList<Caixa> Contorno(Area area, int espessura)
    {
        var caixa = Caixa.Da(area);
        var traco = Math.Min(espessura, Math.Min(caixa.Largura, caixa.Altura) / 2);
        return
        [
            caixa with { Altura = traco },
            new(caixa.X, caixa.Base - traco, caixa.Largura, traco),
            caixa with { Largura = traco },
            new(caixa.Direita - traco, caixa.Y, traco, caixa.Altura),
        ];
    }

    /// <summary>
    /// Toda a tinta que não é bolha. Os textos entram pelas caixas de glifos medidas pelo desenhista do servidor
    /// (<paramref name="caixasDeTexto"/>, por id do elemento), em qualquer cor: o texto quase branco só não conta como
    /// estrutura de alinhamento, e continua sujeito à folga das bolhas;
    /// para um logo ou uma imagem, a caixa já ajustada, quando informada, ou a do elemento.
    /// </summary>
    public static IEnumerable<TintaDoElemento> Listar(
        DocumentoDesenho documento, IReadOnlyDictionary<string, IReadOnlyList<Area>> caixasDeTexto)
    {
        var raio = documento.Bolha.Raio;
        return documento.Elementos.SelectMany(elemento => Do(elemento, raio, caixasDeTexto)
            .Select(caixa => new TintaDoElemento(elemento.Id, caixa))
            .Concat(elemento is ElementoGradeDeQuestoes { FundoNumeracao: Desenho.FundoDaNumeracao.Cinza } grade
                ? FundosDaNumeracao(grade, raio).Select(caixa => new TintaDoElemento(grade.Id, caixa, true))
                : []));
    }

    private static IEnumerable<Caixa> Do(
        ElementoDoDesenho elemento, int raio, IReadOnlyDictionary<string, IReadOnlyList<Area>> caixasDeTexto)
    {
        IEnumerable<Caixa> Textos() => caixasDeTexto.TryGetValue(elemento.Id, out var linhas)
            ? linhas.Select(Caixa.Da)
            : [];

        return elemento switch
        {
            ElementoRetangulo r => r.Preenchimento == PreenchimentoDoRetangulo.Cinza
                ? [Caixa.Da(new Area(r.X, r.Y, r.Largura, r.Altura))]
                : Contorno(new Area(r.X, r.Y, r.Largura, r.Altura), r.Espessura),
            ElementoCaixaDeTexto c => c.Espessura > 0
                ? [.. Contorno(new Area(c.X, c.Y, c.Largura, c.Altura), c.Espessura), .. Textos()]
                : Textos(),
            ElementoLinha l => [Caixa.Da(new Area(l.X, l.Y, l.Largura, l.Altura))],
            ElementoTexto => Textos(),
            ElementoLogo g => caixasDeTexto.ContainsKey(g.Id)
                ? Textos()
                : [Caixa.Da(new Area(g.X, g.Y, g.Largura, g.Altura))],
            ElementoImagem i => caixasDeTexto.ContainsKey(i.Id)
                ? Textos()
                : [Caixa.Da(new Area(i.X, i.Y, i.Largura, i.Altura))],
            ElementoGradeDeQuestoes grade => DaGrade(grade, raio),
            ElementoQuadroDeFlags quadro => GeometriaDoDesenho.BolhasDoQuadro(quadro)
                .Where(b => !string.IsNullOrWhiteSpace(b.Item.Rotulo))
                .Select(b => Rotulo(b.X, b.Y, raio, quadro.LarguraRotulo)),
            _ => [],
        };
    }

    private static IEnumerable<Caixa> DaGrade(ElementoGradeDeQuestoes grade, int raio)
    {
        foreach (var bolha in GeometriaDoDesenho.BolhasDaGrade(grade))
        {
            if (grade.Numeracao && bolha.Alternativa == 0)
            {
                yield return Numero(bolha.X, bolha.Y, raio);
            }

            if (grade.CabecalhoDeLetras && bolha.Linha == 0)
            {
                yield return LetraDoCabecalho(bolha.X, bolha.Y, raio);
            }
        }
    }
}
