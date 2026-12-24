using System.Globalization;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>Uma regra bloqueante que o desenho viola (o rascunho é gravado; não renderiza).</summary>
public sealed record ProblemaDeDesenho(string Codigo, string Mensagem, string? ElementoId = null);

/// <summary>Códigos de problema do contrato <c>desenho-v1</c>.</summary>
public static class CodigosDeProblema
{
    public const string ComponenteObrigatorio = "componente-obrigatorio";
    public const string Numeracao = "numeracao";
    public const string QuantidadeQuestoes = "quantidade-questoes";
    public const string QuantidadeAlternativas = "quantidade-alternativas";
    public const string QuantidadeFlags = "quantidade-flags";
    public const string QuantidadeCodigo = "quantidade-codigo";
    public const string LinhaDeCodigoIncompleta = "linha-de-codigo-incompleta";
    public const string NomeDeFlag = "nome-de-flag";
    public const string FlagNaoIsolada = "flag-nao-isolada";
    public const string ForaDaPagina = "fora-da-pagina";
    public const string BolhasProximas = "bolhas-proximas";
    public const string FolgaDaBolha = "folga-da-bolha";
    public const string RegiaoDoQr = "regiao-do-qr";
    public const string Agrupamento = "agrupamento";
    public const string CaractereCircular = "caractere-circular";
    public const string LogoIndisponivel = "logo-indisponivel";
    public const string FundoEscuro = "fundo-escuro";
    public const string ImagemAusente = "imagem-ausente";
    public const string ImagensExcessivas = "imagens-excessivas";
    public const string CorDaBolhaClara = "cor-bolha-clara";
}

/// <summary>Largura e altura, em pixels, de uma imagem do repositório do template.</summary>
public sealed record DimensoesDeImagem(int Largura, int Altura);

/// <summary>
/// As regras de leitura sobre o desenho (contratos <c>desenho-v1</c> e <c>desenho-v2</c>, "Regras"), menos <c>agrupamento</c> (motor) e
/// <c>logo-indisponivel</c> (cadastro de logos), que vêm das portas.
/// </summary>
public static class ValidadorDeDesenho
{
    public const double DistanciaEntreBolhas = 2.3;
    public const double FolgaAteATinta = 1.6;
    public const double ToleranciaDaFlag = 0.6;
    private const double Epsilon = 1e-6;

    /// <summary>
    /// Muito acima do cartão maior possível (200 × 10 + flags + código): passando disso as quantidades já estão erradas
    /// e as conferências de geometria, quadráticas, são dispensadas.
    /// </summary>
    public const int BolhasParaConferirGeometria = 6000;

    /// <summary>Percentil 5 do cinza da camada de fundo abaixo disto (0,60): as marcas deixam de se distinguir.</summary>
    public const int CinzaMinimoDoFundo = 153;

    /// <summary>Soma dos pixels das imagens distintas de um documento.</summary>
    public const long PixelsDasImagensMaximo = 30_000_000;

    private const string CaracteresCirculares = "●○◯⚪⚫◉◎◍⊙⦿⭕❍";

    /// <summary>Caracteres em forma de círculo, que a leitura confunde com bolha.</summary>
    public static bool TemCaractereCircular(string texto) => texto.AsSpan().IndexOfAny(CaracteresCirculares) >= 0;

    private sealed record Bolha(string ElementoId, double X, double Y, bool Flag);

    /// <summary>Bolhas que as grades pedem, sem gerar a geometria (as quantidades vêm do usuário).</summary>
    public static long BolhasDasGrades(DocumentoDesenho documento)
        => documento.Elementos.OfType<ElementoGradeDeQuestoes>().Sum(g => (long)g.TotalDeQuestoes * g.Alternativas);

    public static IReadOnlyList<ProblemaDeDesenho> Validar(
        DocumentoDesenho documento,
        Template template,
        PerfilDeVersao perfil,
        IReadOnlyDictionary<string, IReadOnlyList<Area>> caixasDeTexto,
        IReadOnlyDictionary<Guid, DimensoesDeImagem>? imagens = null,
        int? percentilDoFundo = null)
    {
        List<ProblemaDeDesenho> problemas = [];
        var grades = documento.Elementos.OfType<ElementoGradeDeQuestoes>().ToList();
        Componentes(documento, grades, problemas);
        Quantidades(documento, grades, template, perfil, problemas);
        Caracteres(documento, problemas);
        Fundo(documento, percentilDoFundo, problemas);
        CoresDasBolhas(documento, problemas);
        Imagens(documento, imagens, problemas);
        if (BolhasDasGrades(documento) <= BolhasParaConferirGeometria)
        {
            Geometria(documento, perfil, caixasDeTexto, problemas);
        }

        return problemas;
    }

    private static void Componentes(
        DocumentoDesenho documento, IReadOnlyList<ElementoGradeDeQuestoes> grades, List<ProblemaDeDesenho> problemas)
    {
        void Exigir(bool ok, string mensagem, string? id = null)
        {
            if (!ok)
            {
                problemas.Add(new ProblemaDeDesenho(CodigosDeProblema.ComponenteObrigatorio, mensagem, id));
            }
        }

        var qrs = documento.Elementos.OfType<ElementoQr>().ToList();
        Exigir(qrs.Count == 1, "O cartão precisa de exatamente um QR Code.", qrs.ElementAtOrDefault(1)?.Id);
        var campos = documento.Elementos.OfType<ElementoCampoAluno>().ToLookup(c => c.Campo);
        foreach (var campo in new[]
                 {
                     CampoDoCartao.Nome, CampoDoCartao.Matricula, CampoDoCartao.Turma, CampoDoCartao.Unidade,
                 })
        {
            Exigir(
                campos[campo].Count() == 1,
                $"O cartão precisa de exatamente um campo {NomeDoCampo(campo)}.",
                campos[campo].ElementAtOrDefault(1)?.Id);
        }

        Exigir(grades.Count > 0, "O cartão precisa de ao menos uma grade de questões.");
        var codigos = documento.Elementos.OfType<ElementoCodigoDeficiencia>().ToList();
        Exigir(codigos.Count <= 1, "Use no máximo um código de deficiência.", codigos.ElementAtOrDefault(1)?.Id);
    }

    private static void Quantidades(
        DocumentoDesenho documento,
        IReadOnlyList<ElementoGradeDeQuestoes> grades,
        Template template,
        PerfilDeVersao perfil,
        List<ProblemaDeDesenho> problemas)
    {
        void Problema(string codigo, string mensagem, string? id = null)
            => problemas.Add(new ProblemaDeDesenho(codigo, mensagem, id));

        if (grades.Count > 0)
        {
            var total = grades.Sum(g => (long)g.TotalDeQuestoes);
            var numeros = total > 1000
                ? []
                : grades.SelectMany(g => Enumerable.Range(g.PrimeiraQuestao, g.TotalDeQuestoes)).Order().ToList();
            if (total > 1000 || !numeros.SequenceEqual(Enumerable.Range(1, numeros.Count)))
            {
                Problema(CodigosDeProblema.Numeracao, "As grades devem numerar as questões de 1 a N, sem buraco nem repetição.");
            }

            if (total != template.QtdQuestoes)
            {
                Problema(
                    CodigosDeProblema.QuantidadeQuestoes,
                    $"O cadastro tem {template.QtdQuestoes} questões; o desenho tem {total.ToString(CultureInfo.InvariantCulture)}.");
            }
        }

        foreach (var grade in grades.Where(g => g.Alternativas != template.QtdAlternativas))
        {
            Problema(
                CodigosDeProblema.QuantidadeAlternativas,
                $"O cadastro tem {template.QtdAlternativas} alternativas; a grade tem {grade.Alternativas}.",
                grade.Id);
        }

        var itens = documento.Elementos.OfType<ElementoQuadroDeFlags>()
            .SelectMany(q => GeometriaDoDesenho.BolhasDoQuadro(q).Select(b => (b.Y, b.Item.Nome, q.Id)))
            .OrderBy(b => b.Y)
            .ToList();
        if (itens.Count != perfil.Flags.Count)
        {
            Problema(
                CodigosDeProblema.QuantidadeFlags,
                $"O cartão tem {perfil.Flags.Count} flags; o desenho tem {itens.Count}.",
                documento.Elementos.OfType<ElementoQuadroDeFlags>().FirstOrDefault()?.Id);
        }
        else if (!itens.Select(i => i.Nome).SequenceEqual(perfil.Flags, StringComparer.Ordinal))
        {
            Problema(
                CodigosDeProblema.NomeDeFlag,
                $"De cima para baixo, as flags devem ser: {string.Join(", ", perfil.Flags)}.",
                itens.Zip(perfil.Flags).First(p => p.First.Nome != p.Second).First.Id);
        }

        var codigo = documento.Elementos.OfType<ElementoCodigoDeficiencia>().FirstOrDefault();
        if (perfil.LetrasCodigo.Length > 0 && codigo is null)
        {
            Problema(
                CodigosDeProblema.QuantidadeCodigo,
                $"O cartão tem {perfil.LetrasCodigo.Length} letras de código de deficiência; falta o componente.");
        }
        else if (perfil.LetrasCodigo.Length == 0 && codigo is not null)
        {
            Problema(CodigosDeProblema.QuantidadeCodigo, "O cadastro não tem letras de código de deficiência.", codigo.Id);
        }

        if (!perfil.LinhasDeCodigoCompletas)
        {
            Problema(
                CodigosDeProblema.LinhaDeCodigoIncompleta,
                $"A versão do txt usa {perfil.PorLinha} letras por linha: {perfil.LetrasCodigo.Length} letras deixam a última incompleta.",
                codigo?.Id);
        }
    }

    private static void Caracteres(DocumentoDesenho documento, List<ProblemaDeDesenho> problemas)
    {
        foreach (var elemento in documento.Elementos)
        {
            IEnumerable<string> textos = elemento switch
            {
                ElementoTexto t => [t.Texto],
                ElementoCaixaDeTexto c => [c.Texto],
                ElementoQuadroDeFlags q => q.Itens.Select(i => i.Rotulo),
                _ => [],
            };
            if (textos.Any(TemCaractereCircular))
            {
                problemas.Add(new ProblemaDeDesenho(
                    CodigosDeProblema.CaractereCircular,
                    "O texto tem um caractere em forma de círculo, que a leitura confunde com bolha.",
                    elemento.Id));
            }
        }
    }

    private static void Fundo(DocumentoDesenho documento, int? percentilDoFundo, List<ProblemaDeDesenho> problemas)
    {
        var escuro = documento.Pagina.Fundo is { Tipo: TipoDeFundo.Cor, Cor: { } cor }
            && CorDoDesenho.Luminancia(cor) < CorDoDesenho.LuminanciaMinimaDoFundo;
        if (escuro || percentilDoFundo < CinzaMinimoDoFundo)
        {
            problemas.Add(new ProblemaDeDesenho(
                CodigosDeProblema.FundoEscuro,
                "O fundo (com a marca d'água) é escuro demais para a leitura: use cores claras ou menos opacidade."));
        }
    }

    private static void CoresDasBolhas(DocumentoDesenho documento, List<ProblemaDeDesenho> problemas)
        => problemas.AddRange(documento.Elementos
            .Where(e => DocumentoDesenho.CorDaBolha(e) is { } cor
                && CorDoDesenho.Luminancia(cor) > CorDoDesenho.LuminanciaMaximaDaBolha)
            .Select(e => new ProblemaDeDesenho(
                CodigosDeProblema.CorDaBolhaClara,
                "A cor das bolhas é clara demais: o leitor não enxerga o anel. Use uma cor mais escura.",
                e.Id)));

    /// <summary>Referência sem imagem no template (nulo = nenhuma existe) e o teto de pixels das distintas.</summary>
    private static void Imagens(
        DocumentoDesenho documento, IReadOnlyDictionary<Guid, DimensoesDeImagem>? imagens, List<ProblemaDeDesenho> problemas)
    {
        var referencias = documento.ImagensReferenciadas();
        if (referencias.Count == 0)
        {
            return;
        }

        bool Ausente(Guid id) => imagens is null || !imagens.ContainsKey(id);
        void Faltando(string onde, string? elementoId = null)
            => problemas.Add(new ProblemaDeDesenho(
                CodigosDeProblema.ImagemAusente, $"A imagem {onde} não está mais no template.", elementoId));

        if (documento.Pagina.Fundo is { Tipo: TipoDeFundo.Imagem, ImagemId: { } fundo } && Ausente(fundo))
        {
            Faltando("de fundo");
        }

        if (documento.Pagina.MarcaDagua is { } marca && Ausente(marca.ImagemId))
        {
            Faltando("da marca d'água");
        }

        foreach (var elemento in documento.Elementos.OfType<ElementoImagem>().Where(e => Ausente(e.ImagemId)))
        {
            Faltando("do componente", elemento.Id);
        }

        var pixels = referencias.Where(id => !Ausente(id)).Sum(id => (long)imagens![id].Largura * imagens[id].Altura);
        if (pixels > PixelsDasImagensMaximo)
        {
            problemas.Add(new ProblemaDeDesenho(
                CodigosDeProblema.ImagensExcessivas,
                "As imagens do cartão somam mais de 30 megapixels: use imagens menores."));
        }
    }

    private static void Geometria(
        DocumentoDesenho documento,
        PerfilDeVersao perfil,
        IReadOnlyDictionary<string, IReadOnlyList<Area>> caixasDeTexto,
        List<ProblemaDeDesenho> problemas)
    {
        var raio = documento.Bolha.Raio;
        var bolhas = Bolhas(documento, perfil).ToList();
        var tintas = CaixasDeTinta.Listar(documento, caixasDeTexto).ToList();
        var campos = documento.Elementos.OfType<ElementoCampoAluno>()
            .Select(c => new TintaDoElemento(c.Id, Caixa.Da(new Area(c.X, c.Y, c.Largura, c.Altura))))
            .ToList();
        HashSet<(string Codigo, string? Primeiro, string? Segundo)> vistos = [];
        void Problema(string codigo, string mensagem, string id, string? outro = null)
        {
            if (vistos.Add((codigo, id, outro)))
            {
                problemas.Add(new ProblemaDeDesenho(codigo, mensagem, id));
            }
        }

        ForaDaPagina(documento, bolhas, tintas, raio, Problema);

        var minima = (DistanciaEntreBolhas * raio) - Epsilon;
        var alturaDaFlag = (ToleranciaDaFlag * raio) + Epsilon;
        for (var i = 0; i < bolhas.Count; i++)
        {
            var a = bolhas[i];
            for (var j = i + 1; j < bolhas.Count; j++)
            {
                var b = bolhas[j];
                var (dx, dy) = (a.X - b.X, a.Y - b.Y);
                if ((dx * dx) + (dy * dy) < minima * minima)
                {
                    Problema(
                        CodigosDeProblema.BolhasProximas,
                        $"Há bolhas a menos de {DistanciaEntreBolhas.ToString(CultureInfo.GetCultureInfo("pt-BR"))} raios entre centros.",
                        a.ElementoId,
                        b.ElementoId);
                }

                if ((a.Flag || b.Flag) && Math.Abs(dy) <= alturaDaFlag)
                {
                    var (flag, outra) = a.Flag ? (a, b) : (b, a);
                    Problema(
                        CodigosDeProblema.FlagNaoIsolada,
                        "Cada flag precisa ficar sozinha na linha, sem outra bolha na mesma altura.",
                        flag.ElementoId,
                        outra.ElementoId);
                }
            }
        }

        var folga = (FolgaAteATinta * raio) - Epsilon;
        var folgaDoFundo = (CaixasDeTinta.DistanciaDoFundoDaNumeracao * raio) - Epsilon;
        foreach (var tinta in tintas.Concat(campos))
        {
            var minimaDaTinta = tinta.FundoDaNumeracao ? folgaDoFundo : folga;
            foreach (var bolha in bolhas)
            {
                if (tinta.Caixa.DistanciaAte(bolha.X, bolha.Y) < minimaDaTinta)
                {
                    Problema(
                        CodigosDeProblema.FolgaDaBolha,
                        "Algo impresso ou um campo do aluno está perto demais de uma bolha.",
                        tinta.ElementoId,
                        bolha.ElementoId);
                }
            }
        }

        foreach (var qr in documento.Elementos.OfType<ElementoQr>())
        {
            var regiao = Caixa.Da(new Area(qr.X, qr.Y, qr.Largura, qr.Altura));
            const string mensagem = "Nada pode ficar impresso na região do QR Code.";
            foreach (var tinta in tintas.Concat(campos).Where(t => t.Caixa.Sobrepoe(regiao)))
            {
                Problema(CodigosDeProblema.RegiaoDoQr, mensagem, tinta.ElementoId, qr.Id);
            }

            foreach (var bolha in bolhas.Where(b => regiao.DistanciaAte(b.X, b.Y) < raio - Epsilon))
            {
                Problema(CodigosDeProblema.RegiaoDoQr, mensagem, bolha.ElementoId, qr.Id);
            }
        }
    }

    private static void ForaDaPagina(
        DocumentoDesenho documento,
        IReadOnlyList<Bolha> bolhas,
        IReadOnlyList<TintaDoElemento> tintas,
        int raio,
        Action<string, string, string, string?> problema)
    {
        const string mensagem = "O componente sai da página.";
        var pagina = new Caixa(0, 0, documento.Pagina.Largura, documento.Pagina.Altura);
        foreach (var bolha in bolhas.Where(b => !new Caixa(b.X - raio, b.Y - raio, 2 * raio, 2 * raio).DentroDe(pagina)))
        {
            problema(CodigosDeProblema.ForaDaPagina, mensagem, bolha.ElementoId, null);
        }

        var caixas = documento.Elementos
            .Select(e => e switch
            {
                ElementoQr c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoRetangulo c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoCaixaDeTexto c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoLinha c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoTexto c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoLogo c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoImagem c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                ElementoCampoAluno c => new TintaDoElemento(e.Id, new Caixa(c.X, c.Y, c.Largura, c.Altura)),
                _ => (TintaDoElemento?)null,
            })
            .OfType<TintaDoElemento>()
            .Concat(tintas);
        foreach (var caixa in caixas.Where(c => !c.Caixa.DentroDe(pagina)))
        {
            problema(CodigosDeProblema.ForaDaPagina, mensagem, caixa.ElementoId, null);
        }
    }

    private static IEnumerable<Bolha> Bolhas(DocumentoDesenho documento, PerfilDeVersao perfil)
        => documento.Elementos.SelectMany(elemento => elemento switch
        {
            ElementoGradeDeQuestoes g => GeometriaDoDesenho.BolhasDaGrade(g).Select(b => new Bolha(g.Id, b.X, b.Y, false)),
            ElementoQuadroDeFlags q => GeometriaDoDesenho.BolhasDoQuadro(q).Select(b => new Bolha(q.Id, b.X, b.Y, true)),
            ElementoCodigoDeficiencia c => GeometriaDoDesenho.BolhasDoCodigo(c, perfil).Select(b => new Bolha(c.Id, b.X, b.Y, false)),
            _ => [],
        });

    private static string NomeDoCampo(CampoDoCartao campo) => campo switch
    {
        CampoDoCartao.Matricula => "Matrícula",
        _ => campo.ToString(),
    };
}
