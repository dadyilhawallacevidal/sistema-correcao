namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>
/// Agrupa anéis em questões como o motor faria; devolve o número de questões ou nulo quando o agrupamento falha.
/// </summary>
public delegate int? ContagemDeQuestoes(
    IReadOnlyList<Circulo> aneis, int qtdAlternativas, int minimoLinhasPorColuna);

/// <summary>Códigos de aviso da versão desenhada (contrato <c>api-desenho</c>, "Avisos").</summary>
public static class CodigosDeAviso
{
    public const string BolhaNaoDetectada = "bolha-nao-detectada";
    public const string CentroDeslocado = "centro-deslocado";
    public const string AnelNaoPrevisto = "anel-nao-previsto";
    public const string QuantidadesDaDeteccao = "quantidades-da-deteccao";
    public const string AlinhamentoFraco = "alinhamento-fraco";
    public const string PertoDaMargem = "perto-da-margem";
    public const string TextoCortado = "texto-cortado";
}

/// <summary>
/// Confere o master gerado: o que a detecção do motor achou contra o desenho. Aqui tudo é aviso;
/// <c>alinhamento-fraco</c> impede publicar a versão e, com fundo, marca d'água ou <c>Imagem</c>, também
/// <c>bolha-nao-detectada</c> e <c>centro-deslocado</c> (<see cref="VersaoLayout.ExigirSemBloqueios"/>). O aviso
/// <c>texto-cortado</c> vem do desenhista.
/// </summary>
public static class ConferenciaDoDesenho
{
    public const double DistanciaDeCasamento = 6;
    public const double ToleranciaDoCentro = 2;
    public const double ToleranciaDoRaio = 3;
    public const int MargemDaBorda = 60;

    public static IReadOnlyList<AvisoDeLayout> Conferir(
        DocumentoDesenho documento,
        GeometriaGerada geometria,
        IReadOnlyList<Circulo> detectados,
        IReadOnlyDictionary<string, IReadOnlyList<Area>> caixasDeTexto,
        ContagemDeQuestoes contar)
    {
        List<AvisoDeLayout> avisos = [];
        var usados = new bool[detectados.Count];
        var ids = IdsDasBolhas(documento, geometria);
        var questoes = geometria.Questoes.SelectMany(q => q.Alternativas).ToList();
        var outras = geometria.Flags.Select(f => f.Bolha).Concat(geometria.Codigo.Select(c => c.Bolha)).ToList();
        HashSet<int> deQuestoes = [];
        HashSet<int> deOutras = [];
        var bloqueante = documento.ExigeConferenciaBloqueante();

        foreach (var (prevista, indice) in questoes.Concat(outras).Select((b, i) => (b, i)))
        {
            var casado = MaisProximo(detectados, usados, prevista);
            if (casado is not { } c)
            {
                avisos.Add(Aviso(
                    CodigosDeAviso.BolhaNaoDetectada, "Uma bolha do desenho não foi encontrada no master.", prevista, ids)
                    with { Bloqueante = bloqueante });
                continue;
            }

            usados[c] = true;
            (indice < questoes.Count ? deQuestoes : deOutras).Add(c);
            var achado = detectados[c];
            if (Distancia(achado, prevista) > ToleranciaDoCentro || Math.Abs(achado.Raio - prevista.Raio) > ToleranciaDoRaio)
            {
                avisos.Add(Aviso(
                    CodigosDeAviso.CentroDeslocado, "Uma bolha saiu deslocada ou com outro tamanho no master.", prevista, ids)
                    with { Bloqueante = bloqueante });
            }
        }

        var textos = documento.Elementos
            .Select(e => e switch
            {
                ElementoTexto t => new Caixa(t.X, t.Y, t.Largura, t.Altura),
                ElementoCaixaDeTexto t => new Caixa(t.X, t.Y, t.Largura, t.Altura),
                ElementoLogo t => new Caixa(t.X, t.Y, t.Largura, t.Altura),
                ElementoImagem t => new Caixa(t.X, t.Y, t.Largura, t.Altura),
                _ => (Caixa?)null,
            })
            .OfType<Caixa>()
            .ToList();
        // O que o próprio sistema imprime ao lado das bolhas (rótulos, números e letras de cabeçalho) também tem
        // formas fechadas: o "A" de "Ausente", num rótulo grande, é detectado como anel.
        var comRotulos = documento.Elementos
            .Where(e => e is ElementoGradeDeQuestoes or ElementoQuadroDeFlags)
            .ToList();
        textos.AddRange(CaixasDeTinta.Listar(documento with { Elementos = comRotulos }, caixasDeTexto).Select(t => t.Caixa));
        bool NoTexto(Circulo anel) => textos.Any(caixa => caixa.DistanciaAte(anel.X, anel.Y) == 0);

        avisos.AddRange(detectados
            .Where((anel, i) => !usados[i] && !NoTexto(anel))
            .Select(anel => Aviso(CodigosDeAviso.AnelNaoPrevisto, "Há algo no master que parece uma bolha.", anel, ids: null)));

        if (geometria.Questoes.Count > 0)
        {
            var paraAgrupar = detectados
                .Where((anel, i) => deQuestoes.Contains(i) || (!deOutras.Contains(i) && !NoTexto(anel)))
                .ToList();
            var alternativas = geometria.Questoes.Max(q => q.Alternativas.Count);
            var total = contar(paraAgrupar, alternativas, GeometriaDoDesenho.MinimoLinhasPorColuna(documento));
            if (total != geometria.Questoes.Count)
            {
                avisos.Add(new AvisoDeLayout(
                    CodigosDeAviso.QuantidadesDaDeteccao,
                    "A leitura do master não reconhece as mesmas questões e alternativas do desenho."));
            }
        }

        if (!documento.Elementos.Any(GeraTinta))
        {
            avisos.Add(new AvisoDeLayout(
                CodigosDeAviso.AlinhamentoFraco,
                "O cartão tem pouca estrutura para o alinhamento da leitura: inclua um texto, uma linha ou uma moldura."));
        }

        PertoDaMargem(documento, geometria, caixasDeTexto, ids, avisos);
        return avisos;
    }

    /// <summary>Estrutura que o alinhamento pode usar: um componente que não imprime nada não conta.</summary>
    private static bool GeraTinta(ElementoDoDesenho elemento) => elemento switch
    {
        ElementoRetangulo r => r.Espessura > 0 || r.Preenchimento == PreenchimentoDoRetangulo.Cinza,
        ElementoCaixaDeTexto c => c.Espessura > 0 || TemTextoVisivel(c.Texto, c.Cor),
        ElementoTexto t => TemTextoVisivel(t.Texto, t.Cor),
        ElementoLinha l => l.Espessura > 0,
        ElementoLogo or ElementoImagem => true,
        _ => false,
    };

    private static bool TemTextoVisivel(string texto, string cor) => !string.IsNullOrWhiteSpace(texto) && CorDoDesenho.Visivel(cor);

    private static void PertoDaMargem(
        DocumentoDesenho documento,
        GeometriaGerada geometria,
        IReadOnlyDictionary<string, IReadOnlyList<Area>> caixasDeTexto,
        IReadOnlyDictionary<(double, double), string> ids,
        List<AvisoDeLayout> avisos)
    {
        var miolo = new Caixa(
            MargemDaBorda,
            MargemDaBorda,
            documento.Pagina.Largura - (2 * MargemDaBorda),
            documento.Pagina.Altura - (2 * MargemDaBorda));
        var bolhas = geometria.Circulos()
            .Where(c => ids.ContainsKey((c.X, c.Y)))
            .Select(c => new TintaDoElemento(ids[(c.X, c.Y)], new Caixa(c.X - c.Raio, c.Y - c.Raio, 2 * c.Raio, 2 * c.Raio)));
        avisos.AddRange(CaixasDeTinta.Listar(documento, caixasDeTexto)
            .Concat(bolhas)
            .Where(t => !t.Caixa.DentroDe(miolo))
            .Select(t => t.ElementoId)
            .Distinct()
            .Select(id => new AvisoDeLayout(
                CodigosDeAviso.PertoDaMargem, "Há impressão a menos de 5 mm da borda da folha.", id)));
    }

    /// <summary>O componente de cada centro de bolha (as do código são do componente de código).</summary>
    private static Dictionary<(double, double), string> IdsDasBolhas(DocumentoDesenho documento, GeometriaGerada geometria)
    {
        Dictionary<(double, double), string> ids = [];
        var codigo = documento.Elementos.OfType<ElementoCodigoDeficiencia>().FirstOrDefault()?.Id;
        foreach (var elemento in documento.Elementos)
        {
            var centros = elemento switch
            {
                ElementoGradeDeQuestoes g => GeometriaDoDesenho.BolhasDaGrade(g).Select(b => ((double)b.X, (double)b.Y)),
                ElementoQuadroDeFlags q => GeometriaDoDesenho.BolhasDoQuadro(q).Select(b => ((double)b.X, (double)b.Y)),
                _ => [],
            };
            foreach (var centro in centros)
            {
                ids.TryAdd(centro, elemento.Id);
            }
        }

        if (codigo is not null)
        {
            foreach (var bolha in geometria.Codigo)
            {
                ids.TryAdd((bolha.Bolha.X, bolha.Bolha.Y), codigo);
            }
        }

        return ids;
    }

    private static int? MaisProximo(IReadOnlyList<Circulo> detectados, bool[] usados, Circulo prevista)
    {
        int? melhor = null;
        var menor = DistanciaDeCasamento;
        for (var i = 0; i < detectados.Count; i++)
        {
            if (!usados[i] && Distancia(detectados[i], prevista) is var d && d <= menor)
            {
                (melhor, menor) = (i, d);
            }
        }

        return melhor;
    }

    private static double Distancia(Circulo a, Circulo b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));

    private static AvisoDeLayout Aviso(
        string codigo, string mensagem, Circulo onde, IReadOnlyDictionary<(double, double), string>? ids)
        => new(
            codigo,
            mensagem,
            ids?.GetValueOrDefault((onde.X, onde.Y)),
            (int)Math.Round(onde.X, MidpointRounding.AwayFromZero),
            (int)Math.Round(onde.Y, MidpointRounding.AwayFromZero));
}
