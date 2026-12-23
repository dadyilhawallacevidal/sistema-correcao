using System.Diagnostics;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>
/// O critério central do editor: o cartão desenhado, renderizado como na publicação, é lido pelo <c>OmrReader</c>
/// com todas as respostas e flags certas (SC-002, SC-003 e SC-006; US1.6 e US2).
/// </summary>
public sealed class CartaoDesenhadoTestes
{
    /// <summary>
    /// Scans com escala e rotação leves e a folha deslocada 100 pontos em cada diagonal. Os limites são os do
    /// alinhamento do motor 0.3.0 (ver <c>specs/001-editor-layout-master/desvios-l1.md</c>): a busca inicial alcança
    /// cerca de 110 pontos, e um cartão em branco com escala no meio de duas candidatas (0,98 ou 1,02) pode ir para revisão.
    /// </summary>
    private static readonly Digitalizacao[] Deslocadas =
    [
        new(1.0, 0.5, 100, 100),
        new(0.96, -0.5, -100, -100),
        new(1.01, 0.3, 100, -100),
        new(1.0, -0.3, -100, 100),
    ];

    /// <summary>Escala no meio das candidatas do motor, só com o cartão preenchido.</summary>
    private static readonly Digitalizacao[] EscalasIntermediarias = [new(0.98, 0.4, 60, 60), new(1.02, -0.4, -60, -60)];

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

    private static DocumentoDesenho Documento(
        ElementoDoDesenho[] elementos, bool comAdornos = true, BolhaDoDesenho? bolha = null)
        => new(
            DocumentoDesenho.VersaoAtual,
            DocumentoDesenho.PaginaA4,
            bolha ?? new BolhaDoDesenho(),
            [.. Cabecalho(), .. comAdornos ? Adornos() : [], .. elementos]);

    private static DocumentoDesenho Desenho(int questoes, bool letraNaBolha = false, ElementoDoDesenho[]? extras = null)
    {
        var grade = questoes switch
        {
            20 => new ElementoGradeDeQuestoes("g", 500, 1400, 2, 10, 1, 4, 90, 100, 900),
            60 => new ElementoGradeDeQuestoes("g", 380, 1400, 3, 20, 1, 5, 90, 90, 700),
            _ => new ElementoGradeDeQuestoes("g", 330, 1350, 4, 23, 1, 5, 70, 84, 520, Quantidade: 90),
        };
        return Documento(
            [
                grade with { LetraNaBolha = letraNaBolha },
                DesenhosDeTeste.Flags(x: 300, y: 900),
                .. extras ?? [],
            ]);
    }

    private static Template Template(int questoes, int? codigo = null)
        => DesenhosDeTeste.Template(questoes, questoes == 20 ? 4 : 5, codigo: codigo);

    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    [InlineData(90)]
    public void Deteccao_do_master_a_no_maximo_dois_pontos_do_desenho(int questoes)
    {
        var cartao = CartaoSintetico.Renderizar(Desenho(questoes), Template(questoes));

        Assert.All(cartao.Geometria.Circulos(), p => Assert.Contains(
            cartao.Detectados, d => Math.Sqrt(Math.Pow(d.X - p.X, 2) + Math.Pow(d.Y - p.Y, 2)) <= 2));
        // Nem rótulo nem número impresso pelo sistema conta como anel.
        Assert.Empty(cartao.Avisos);
    }

    [Fact]
    public void O_mesmo_documento_gera_o_mesmo_png()
    {
        var documento = Desenho(20, letraNaBolha: true);

        Assert.Equal(
            CartaoSintetico.Renderizar(documento, Template(20)).Master,
            CartaoSintetico.Renderizar(documento, Template(20)).Master);
    }

    [Theory]
    [InlineData(20)]
    [InlineData(60)]
    [InlineData(90)]
    public void Le_o_cartao_marcado_em_qualquer_posicao_do_scanner(int questoes)
    {
        var documento = Desenho(questoes);
        var cartao = CartaoSintetico.Renderizar(documento, Template(questoes));
        var marcas = Preenchimento.Variado(cartao.Geometria);

        Assert.All(
            [Digitalizacao.Reta, .. Deslocadas],
            d => CartaoSintetico.LerEConferir(cartao, documento, marcas, d));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Le_com_e_sem_a_letra_na_bolha_marcado_e_em_branco(bool letraNaBolha)
    {
        var documento = Desenho(20, letraNaBolha);
        var cartao = CartaoSintetico.Renderizar(documento, Template(20));

        Assert.All(
            [Deslocadas[0], Deslocadas[1] with { Binaria = false }],
            d =>
            {
                CartaoSintetico.LerEConferir(cartao, documento, Preenchimento.Variado(cartao.Geometria), d);
                CartaoSintetico.LerEConferir(cartao, documento, Preenchimento.Nenhum, d);
            });
    }

    [Fact]
    public void Le_o_codigo_de_deficiencia_com_rotulos_em_branco_e_preenchido()
    {
        var documento = Desenho(20, extras: [DesenhosDeTeste.Codigo(x: 1400, y: 945)]);
        var cartao = CartaoSintetico.Renderizar(documento, Template(20, codigo: 10));
        var marcas = Preenchimento.Variado(cartao.Geometria);

        Assert.Equal(2, marcas.Codigo.Length);
        Assert.All(
            [Deslocadas[2], Deslocadas[3] with { Binaria = false }],
            d =>
            {
                CartaoSintetico.LerEConferir(cartao, documento, marcas, d);
                CartaoSintetico.LerEConferir(cartao, documento, Preenchimento.Nenhum, d);
            });
    }

    [Fact]
    public void Le_o_cartao_minimo_sem_nenhum_adorno()
    {
        var documento = Documento(
            [new ElementoGradeDeQuestoes("g", 500, 1400, 2, 10, 1, 4, 90, 100, 900), DesenhosDeTeste.Flags(x: 300, y: 900)],
            comAdornos: false);
        var cartao = CartaoSintetico.Renderizar(documento, Template(20));
        var marcas = Preenchimento.Variado(cartao.Geometria);

        Assert.All(
            [Digitalizacao.Reta, .. Deslocadas],
            d => CartaoSintetico.LerEConferir(cartao, documento, marcas, d));
    }

    /// <summary>
    /// Raios e espessuras dos extremos do contrato, com o passo mínimo (2,3 raios) nas grades. O scanner aqui é o de
    /// mesa bem alimentado (sem redução, giro de 0,2 grau e folha a 40 pontos): nos extremos a estrutura para o
    /// alinhamento é pouca e, em posições mais difíceis, o cartão vai para revisão (desvios-l1.md).
    /// </summary>
    [Theory]
    [InlineData(14, 1)]
    [InlineData(14, 3)]
    [InlineData(23, 3)]
    [InlineData(44, 3)]
    [InlineData(44, 11)]
    public void Le_nos_extremos_de_raio_espessura_e_passo(int raio, int espessura)
    {
        var passo = (int)Math.Ceiling(ValidadorDeDesenho.DistanciaEntreBolhas * raio);
        var documento = Documento(
            [
                new ElementoGradeDeQuestoes("g", 500, 1400, 2, 10, 1, 4, passo, passo, 900),
                DesenhosDeTeste.Flags(x: 300, y: 890, passoY: 105),
            ],
            bolha: new BolhaDoDesenho(raio, espessura));
        var cartao = CartaoSintetico.Renderizar(documento, Template(20));
        var marcas = Preenchimento.Variado(cartao.Geometria);

        Assert.Empty(cartao.Avisos);
        Assert.All(cartao.Geometria.Circulos(), p => Assert.Contains(
            cartao.Detectados, d => Math.Sqrt(Math.Pow(d.X - p.X, 2) + Math.Pow(d.Y - p.Y, 2)) <= 2));
        Assert.All(
            [Digitalizacao.Reta, new Digitalizacao(1.0, 0.2, 40, 40), new Digitalizacao(1.0, -0.2, -40, -40, Binaria: false)],
            d =>
            {
                CartaoSintetico.LerEConferir(cartao, documento, marcas, d);
                CartaoSintetico.LerEConferir(cartao, documento, Preenchimento.Nenhum, d);
            });
    }

    /// <summary>Entre duas escalas candidatas do motor o cartão preenchido ainda é lido por inteiro.</summary>
    [Fact]
    public void Le_o_cartao_preenchido_em_escala_intermediaria()
    {
        var documento = Desenho(90);
        var cartao = CartaoSintetico.Renderizar(documento, Template(90));
        var marcas = Preenchimento.Variado(cartao.Geometria);

        Assert.All(EscalasIntermediarias, d => CartaoSintetico.LerEConferir(cartao, documento, marcas, d));
    }

    [Fact]
    public void Renderiza_200_questoes_em_menos_de_um_minuto()
    {
        var documento = Documento(
            [
                new ElementoGradeDeQuestoes("g", 330, 1300, 4, 50, 1, 5, 47, 40, 520),
                DesenhosDeTeste.Flags(x: 300, y: 850),
            ],
            comAdornos: false,
            bolha: new BolhaDoDesenho(17, 2));
        var relogio = Stopwatch.StartNew();

        var cartao = CartaoSintetico.Renderizar(documento, DesenhosDeTeste.Template(200, 5));

        Assert.InRange(relogio.Elapsed, TimeSpan.Zero, TimeSpan.FromMinutes(1));
        Assert.Equal(200, cartao.Geometria.Questoes.Count);
        CartaoSintetico.LerEConferir(cartao, documento, Preenchimento.Variado(cartao.Geometria), Deslocadas[0]);
    }
}
