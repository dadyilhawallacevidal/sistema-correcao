using OmrEngine.Contracts;
using OmrEngine.Layouts;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Infra.Desenho;

/// <summary>Adaptador do motor OMR para o cartão desenhado. Sem estado.</summary>
public sealed class MotorDoDesenho : IMotorDeDesenho
{
    private const string Letras = "ABCDEFGHIJ";

    public string SerializarLayout(string id, string versaoTxt, GeometriaGerada geometria)
    {
        Dictionary<string, BolhaLayout> flags = [];
        for (var i = 0; i < geometria.Flags.Count; i++)
        {
            // Como no motor: a letra é a posição da flag no perfil ('1', '2'...).
            flags.TryAdd(geometria.Flags[i].Nome, Bolha((char)('1' + i), geometria.Flags[i].Bolha));
        }

        var qr = geometria.Qr;
        var layout = new TemplateLayout(
            id,
            versaoTxt,
            DocumentoDesenho.PaginaA4.Largura,
            DocumentoDesenho.PaginaA4.Altura,
            geometria.RaioBolha,
            [],
            new RegiaoLayout(qr.X, qr.Y, qr.Largura, qr.Altura),
            [
                .. geometria.Questoes.Select(q => new QuestaoLayout(
                    q.Numero, [.. q.Alternativas.Select((b, i) => Bolha(Letras[i], b))])),
            ],
            flags,
            [.. geometria.Codigo.Select(c => Bolha(c.Letra, c.Bolha))]);
        return TemplateLayoutJson.Serializar(layout);
    }

    public GeometriaGerada LerGeometria(string layoutJson)
    {
        var layout = TemplateLayoutJson.Desserializar(layoutJson);
        // O leitor do motor deixa nulo (ou zero) o que o JSON não traz.
        if (layout.Questoes is null || layout.Qr is null || layout.Flags is null
            || layout.CodigoDeficiencia is null || layout.LarguraMaster <= 0)
        {
            throw new InvalidDataException("O layout não tem a largura do master, o QR ou as listas de bolhas.");
        }

        var escala = (double)DocumentoDesenho.PaginaA4.Largura / layout.LarguraMaster;
        Circulo Circulo(BolhaLayout b) => new(b.X * escala, b.Y * escala, b.Raio * escala);
        int Arredondar(double valor) => (int)Math.Round(valor * escala, MidpointRounding.AwayFromZero);

        return new GeometriaGerada(
            layout.RaioBolha * escala,
            [.. layout.Questoes.OrderBy(q => q.Numero).Select(q => new QuestaoGerada(q.Numero, [.. q.Alternativas.Select(Circulo)]))],
            [.. layout.Flags.OrderBy(f => f.Value.Y).ThenBy(f => f.Value.X).Select(f => new FlagGerada(f.Key, Circulo(f.Value)))],
            [.. layout.CodigoDeficiencia.Select(b => new CodigoGerado(b.Letra, Circulo(b)))],
            new Area(
                Arredondar(layout.Qr.X), Arredondar(layout.Qr.Y), Arredondar(layout.Qr.Largura), Arredondar(layout.Qr.Altura)));
    }

    public byte[] GerarReferencia(byte[] master)
    {
        using var imagem = new MemoryStream(master, writable: false);
        return new ExtratorLayout().GerarReferencia(imagem);
    }

    public IReadOnlyList<Circulo> DetectarBolhas(byte[] master)
    {
        using var imagem = new MemoryStream(master, writable: false);
        return [.. new ExtratorLayout().DetectarBolhas(imagem).Select(c => new Circulo(c.X, c.Y, c.Raio))];
    }

    public ProblemaDeDesenho? VerificarAgrupamento(DocumentoDesenho documento, int qtdAlternativas)
    {
        var bolhas = documento.Elementos.OfType<ElementoGradeDeQuestoes>().Sum(g => (long)g.TotalDeQuestoes * g.Alternativas);
        // Sem grade, ou muito além de qualquer cartão: as outras regras já acusam.
        if (bolhas is 0 or > ValidadorDeDesenho.BolhasParaConferirGeometria)
        {
            return null;
        }

        var questoes = GeometriaDoDesenho.Questoes(documento);
        var grupos = Agrupar(
            [.. questoes.SelectMany(q => q.Alternativas)],
            documento.Bolha.Raio,
            qtdAlternativas,
            GeometriaDoDesenho.MinimoLinhasPorColuna(documento));
        var esperados = questoes.Select(q => Chave(q.Alternativas.Select(b => (b.X, b.Y)))).Order(StringComparer.Ordinal);
        var achados = grupos?.Select(q => Chave(q.Alternativas.Select(b => (b.X, b.Y)))).Order(StringComparer.Ordinal);
        return achados is not null && esperados.SequenceEqual(achados, StringComparer.Ordinal)
            ? null
            : new ProblemaDeDesenho(
                CodigosDeProblema.Agrupamento,
                "A leitura não separa as bolhas nas questões do desenho: afaste as colunas ou confira as alternativas.");
    }

    public int? ContarQuestoes(IReadOnlyList<Circulo> aneis, int qtdAlternativas, int minimoLinhasPorColuna)
    {
        if (aneis.Count == 0)
        {
            return 0;
        }

        var raios = aneis.Select(a => a.Raio).Order().ToList();
        return Agrupar(aneis, raios[raios.Count / 2], qtdAlternativas, minimoLinhasPorColuna)?.Count;
    }

    /// <summary>O agrupamento do motor só sobre questões; nulo quando ele falha (bolha isolada).</summary>
    private static IReadOnlyList<QuestaoLayout>? Agrupar(
        IReadOnlyList<Circulo> centros, double raio, int qtdAlternativas, int minimoLinhasPorColuna)
    {
        var opcoes = new OpcoesAgrupamento
        {
            Alternativas = Letras[..qtdAlternativas],
            NomesFlags = [],
            LetrasCodigoDeficiencia = string.Empty,
            MinimoLinhasPorColuna = minimoLinhasPorColuna,
        };
        try
        {
            return AgrupadorBolhas.Agrupar([.. centros.Select(c => new PontoLayout(c.X, c.Y))], raio, opcoes).Questoes;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static string Chave(IEnumerable<(double X, double Y)> centros)
        => string.Join(';', centros.Order().Select(c => FormattableString.Invariant($"{c.X},{c.Y}")));

    private static BolhaLayout Bolha(char letra, Circulo circulo) => new(letra, circulo.X, circulo.Y, circulo.Raio);
}
