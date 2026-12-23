using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>Uma questão com as bolhas na ordem das letras (A, B, C...).</summary>
public sealed record QuestaoGerada(int Numero, IReadOnlyList<Circulo> Alternativas);

public sealed record FlagGerada(string Nome, Circulo Bolha);

public sealed record CodigoGerado(char Letra, Circulo Bolha);

/// <summary>
/// A geometria de leitura de um cartão no espaço do master (2480 de largura): a que sai do desenho ou de um
/// <c>layout.json</c>.
/// </summary>
/// <param name="Questoes">Ordenadas pelo número.</param>
/// <param name="Flags">De cima para baixo (a ordem do perfil).</param>
/// <param name="Codigo">Na ordem das letras.</param>
/// <param name="Qr">Região do QR.</param>
public sealed record GeometriaGerada(
    double RaioBolha,
    IReadOnlyList<QuestaoGerada> Questoes,
    IReadOnlyList<FlagGerada> Flags,
    IReadOnlyList<CodigoGerado> Codigo,
    Area Qr)
{
    /// <summary>Todas as bolhas: questões, flags e código.</summary>
    public IEnumerable<Circulo> Circulos()
        => Questoes.SelectMany(q => q.Alternativas).Concat(Flags.Select(f => f.Bolha)).Concat(Codigo.Select(c => c.Bolha));

    public ResumoLayout Resumo(int largura, int altura)
        => new(
            largura,
            altura,
            Questoes.Count,
            Questoes.Count == 0 ? 0 : Questoes.Max(q => q.Alternativas.Count),
            Flags.Count,
            Codigo.Count,
            0,
            Qr);
}

/// <summary>Bolha de uma grade: número da questão e índices de coluna, linha e alternativa (base 0).</summary>
public readonly record struct BolhaDaGrade(int Numero, int Coluna, int Linha, int Alternativa, int X, int Y);

public readonly record struct BolhaDaFlag(FlagDoQuadro Item, int X, int Y);

public readonly record struct BolhaDoCodigo(char Letra, int X, int Y);

/// <summary>Onde ficam as bolhas e os campos de um desenho (contrato <c>desenho-v1</c>, "Posição das bolhas").</summary>
public static class GeometriaDoDesenho
{
    public static IEnumerable<BolhaDaGrade> BolhasDaGrade(ElementoGradeDeQuestoes grade)
    {
        for (var i = 0; i < grade.TotalDeQuestoes; i++)
        {
            var (coluna, linha) = (i / grade.QuestoesPorColuna, i % grade.QuestoesPorColuna);
            for (var a = 0; a < grade.Alternativas; a++)
            {
                yield return new BolhaDaGrade(
                    grade.PrimeiraQuestao + i,
                    coluna,
                    linha,
                    a,
                    grade.X + (coluna * grade.PassoColuna) + (a * grade.PassoAlternativa),
                    grade.Y + (linha * grade.PassoQuestao));
            }
        }
    }

    public static IEnumerable<BolhaDaFlag> BolhasDoQuadro(ElementoQuadroDeFlags quadro)
        => quadro.Itens.Select((item, i) => new BolhaDaFlag(item, quadro.X, quadro.Y + (i * quadro.PassoY)));

    public static IEnumerable<BolhaDoCodigo> BolhasDoCodigo(ElementoCodigoDeficiencia codigo, PerfilDeVersao perfil)
        => perfil.LetrasCodigo.Select((letra, i) => new BolhaDoCodigo(
            letra,
            codigo.X + (i % perfil.PorLinha * codigo.PassoX),
            codigo.Y + (i / perfil.PorLinha * codigo.PassoY)));

    public static IReadOnlyList<QuestaoGerada> Questoes(DocumentoDesenho documento)
    {
        var raio = documento.Bolha.Raio;
        return
        [
            .. documento.Elementos.OfType<ElementoGradeDeQuestoes>()
                .SelectMany(grade => BolhasDaGrade(grade)
                    .GroupBy(b => b.Numero)
                    .Select(g => new QuestaoGerada(g.Key, [.. g.Select(b => new Circulo(b.X, b.Y, raio))])))
                .OrderBy(q => q.Numero),
        ];
    }

    public static GeometriaGerada Bolhas(DocumentoDesenho documento, PerfilDeVersao perfil)
    {
        var raio = documento.Bolha.Raio;
        return new GeometriaGerada(
            raio,
            Questoes(documento),
            [
                .. documento.Elementos.OfType<ElementoQuadroDeFlags>()
                    .SelectMany(BolhasDoQuadro)
                    .OrderBy(b => b.Y)
                    .Select(b => new FlagGerada(b.Item.Nome, new Circulo(b.X, b.Y, raio))),
            ],
            [
                .. documento.Elementos.OfType<ElementoCodigoDeficiencia>()
                    .SelectMany(c => BolhasDoCodigo(c, perfil))
                    .Select(b => new CodigoGerado(b.Letra, new Circulo(b.X, b.Y, raio))),
            ],
            RegiaoDoQr(documento));
    }

    /// <summary>As cinco posições (QR e campos do aluno); o que faltar no desenho fica no padrão.</summary>
    public static IReadOnlyList<Posicao> Posicoes(DocumentoDesenho documento)
    {
        var informadas = documento.Elementos
            .Select(e => e switch
            {
                ElementoQr qr => new Posicao(CampoDoCartao.Qr, new Area(qr.X, qr.Y, qr.Largura, qr.Altura), null),
                ElementoCampoAluno campo => new Posicao(
                    campo.Campo, new Area(campo.X, campo.Y, campo.Largura, campo.Altura), campo.TamanhoFonte),
                _ => null,
            })
            .OfType<Posicao>()
            .DistinctBy(p => p.Campo);
        return RegrasPosicao.Completar(informadas, RegiaoDoQr(documento));
    }

    /// <summary>A região do QR do desenho; sem elemento de QR, a padrão.</summary>
    public static Area RegiaoDoQr(DocumentoDesenho documento)
        => documento.Elementos.OfType<ElementoQr>().FirstOrDefault() is { } qr
            ? new Area(qr.X, qr.Y, qr.Largura, qr.Altura)
            : RegrasPosicao.QrPadrao;

    /// <summary>O menor entre 4 e o número de linhas da coluna mais curta (parâmetro do agrupamento do motor).</summary>
    public static int MinimoLinhasPorColuna(DocumentoDesenho documento)
        => documento.Elementos.OfType<ElementoGradeDeQuestoes>()
            .SelectMany(g => Enumerable.Range(0, g.Colunas)
                .Select(c => Math.Min(g.QuestoesPorColuna, g.TotalDeQuestoes - (c * g.QuestoesPorColuna)))
                .Where(linhas => linhas > 0))
            .Append(4)
            .Min();
}
