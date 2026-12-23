using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Desenhos sintéticos dos testes. O padrão passa em todas as regras para 20 questões ABCD sem código.</summary>
internal static class DesenhosDeTeste
{
    public static readonly string[] NomesDasFlags = ["ausente", "deficiente", "abandono", "transferido"];

    public static ElementoQr Qr(int x = 100, int y = 100, int lado = 540) => new("qr", x, y, lado, lado);

    public static IReadOnlyList<ElementoCampoAluno> Campos() =>
    [
        new("nome", 700, 180, CampoDoCartao.Nome, 1600, 70, 11),
        new("matricula", 700, 270, CampoDoCartao.Matricula, 700, 60, 11),
        new("turma", 700, 350, CampoDoCartao.Turma, 900, 60, 11),
        new("unidade", 700, 430, CampoDoCartao.Unidade, 1600, 60, 11),
    ];

    public static ElementoGradeDeQuestoes Grade(
        string id = "g1",
        int x = 400,
        int y = 1600,
        int colunas = 2,
        int porColuna = 10,
        int primeira = 1,
        int alternativas = 4,
        int passoAlternativa = 90,
        int passoQuestao = 90,
        int passoColuna = 800)
        => new(id, x, y, colunas, porColuna, primeira, alternativas, passoAlternativa, passoQuestao, passoColuna);

    public static ElementoQuadroDeFlags Flags(
        string id = "f1", int x = 400, int y = 900, int passoY = 90, params string[] nomes)
        => new(id, x, y, passoY, [.. (nomes.Length == 0 ? NomesDasFlags : nomes).Select(n => new FlagDoQuadro(n, Rotulo(n)))]);

    public static ElementoCodigoDeficiencia Codigo(int x = 1400, int y = 945, int passoX = 90, int passoY = 90)
        => new("cod", x, y, passoX, passoY);

    public static DocumentoDesenho Documento(params ElementoDoDesenho[] elementos)
        => new(DocumentoDesenho.VersaoAtual, DocumentoDesenho.PaginaA4, new BolhaDoDesenho(), elementos);

    /// <summary>QR, campos, uma grade de 20 questões e o quadro de flags, mais os extras.</summary>
    public static DocumentoDesenho Padrao(params ElementoDoDesenho[] extras)
        => Documento([Qr(), .. Campos(), Grade(), Flags(), .. extras]);

    /// <summary>O padrão sem os elementos cujos ids vierem, seguidos dos novos.</summary>
    public static DocumentoDesenho Trocando(IReadOnlyCollection<string> sem, params ElementoDoDesenho[] novos)
        => Documento([.. Padrao().Elementos.Where(e => !sem.Contains(e.Id)), .. novos]);

    public static Template Template(
        int questoes = 20, int alternativas = 4, int? flags = null, int? codigo = null, string versao = "1.2")
    {
        var template = new Template(TipoTemplate.Prova, 7, "Desenhado", questoes, alternativas, versao);
        template.ConfigurarCartao(OrigemDoMaster.Desenho, flags, codigo, emUso: false);
        return template;
    }

    private static string Rotulo(string nome) => char.ToUpperInvariant(nome[0]) + nome[1..];
}
