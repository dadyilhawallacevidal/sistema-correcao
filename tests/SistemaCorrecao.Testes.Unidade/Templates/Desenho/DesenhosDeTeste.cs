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

    /// <summary>
    /// Os três desenhos de referência (SC-004 e SC-005 da 002): só recursos da versão 1 do documento, para o master
    /// gerado ser comparável, pixel a pixel, com o da 0.3.0.
    /// </summary>
    public static readonly string[] NomesDasReferencias =
        ["referencia-basico", "referencia-grade-dupla", "referencia-flags-codigo"];

    public static (DocumentoDesenho Documento, Template Template) Referencia(string nome) => nome switch
    {
        "referencia-basico" => (
            Documento(
                [
                    .. Cabecalho(),
                    .. Adornos(),
                    new ElementoGradeDeQuestoes("g", 500, 1400, 2, 10, 1, 4, 90, 100, 900),
                    Flags(x: 300, y: 900),
                ]),
            Template(20)),
        "referencia-grade-dupla" => (
            Documento(
                [
                    .. Cabecalho(),
                    .. Adornos(),
                    new ElementoCaixaDeTexto(
                        "avisos", 800, 850, 1400, 150, 3, "Instruções: não rasure, não dobre e use caneta azul ou preta.",
                        9, Negrito: true, Alinhamento: AlinhamentoDoTexto.Centro),
                    new ElementoRetangulo("faixa", 800, 1010, 1400, 40, 2, PreenchimentoDoRetangulo.Cinza),
                    new ElementoLogo("lg", 2000, 2900, 200, 200, DonoDoLogo.Cliente),
                    new ElementoGradeDeQuestoes(
                        "g1", 380, 1400, 3, 20, 1, 5, 90, 90, 700, LetraNaBolha: true, CabecalhoDeLetras: true),
                    Flags(x: 300, y: 900),
                ]),
            Template(60, 5)),
        "referencia-flags-codigo" => (
            Documento(
                [
                    .. Cabecalho(),
                    .. Adornos(),
                    new ElementoTexto(
                        "rodape", 1400, 3000, 800, 80, "Código de deficiência", 8, Alinhamento: AlinhamentoDoTexto.Direita),
                    new ElementoGradeDeQuestoes("g", 330, 1350, 4, 23, 1, 5, 70, 84, 520, Quantidade: 90),
                    Flags(x: 300, y: 900),
                    Codigo(x: 1400, y: 945),
                ]),
            Template(90, 5, codigo: 10)),
        _ => throw new ArgumentOutOfRangeException(nameof(nome), nome, null),
    };

    private static ElementoDoDesenho[] Cabecalho() =>
    [
        new ElementoQr("qr", 200, 200, 540, 540),
        new ElementoCampoAluno("nome", 800, 300, CampoDoCartao.Nome, 1450, 70, 11),
        new ElementoCampoAluno("matricula", 800, 400, CampoDoCartao.Matricula, 700, 60, 11),
        new ElementoCampoAluno("turma", 800, 490, CampoDoCartao.Turma, 900, 60, 11),
        new ElementoCampoAluno("unidade", 800, 580, CampoDoCartao.Unidade, 1450, 60, 11),
    ];

    private static ElementoDoDesenho[] Adornos() =>
    [
        new ElementoTexto("titulo", 800, 130, 1450, 130, "AVALIAÇÃO DIAGNÓSTICA", 14, true, AlinhamentoDoTexto.Centro),
        new ElementoLinha("linha", 200, 790, 2080, OrientacaoDaLinha.Horizontal, 5),
        new ElementoRetangulo("moldura", 200, 1280, 2080, 2010, 4),
        new ElementoTexto("instrucao", 1400, 1100, 850, 110, "Preencha todo o círculo.", 10),
    ];

    private static string Rotulo(string nome) => char.ToUpperInvariant(nome[0]) + nome[1..];
}
