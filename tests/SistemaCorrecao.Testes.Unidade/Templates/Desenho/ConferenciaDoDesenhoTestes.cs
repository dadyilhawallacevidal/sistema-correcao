using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class ConferenciaDoDesenhoTestes
{
    private static readonly PerfilDeVersao Perfil = PerfilDeVersao.PerfilEfetivo("1.2", null, 10);

    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Area>> SemTextos =
        new Dictionary<string, IReadOnlyList<Area>>();

    private static readonly ElementoTexto Titulo = new("t", 1600, 700, 700, 300, "título", 20);

    private static DocumentoDesenho Documento(params ElementoDoDesenho[] extras)
        => DesenhosDeTeste.Padrao([DesenhosDeTeste.Codigo(), Titulo, .. extras]);

    private static GeometriaGerada Geometria(DocumentoDesenho documento) => GeometriaDoDesenho.Bolhas(documento, Perfil);

    private static IReadOnlyList<AvisoDeLayout> Conferir(
        DocumentoDesenho documento,
        Func<List<Circulo>, IReadOnlyList<Circulo>>? detectar = null,
        int? questoes = null,
        List<IReadOnlyList<Circulo>>? agrupados = null)
    {
        var geometria = Geometria(documento);
        var detectados = geometria.Circulos().ToList();
        return ConferenciaDoDesenho.Conferir(
            documento,
            geometria,
            detectar is null ? detectados : detectar(detectados),
            SemTextos,
            (aneis, alternativas, minimo) =>
            {
                agrupados?.Add(aneis);
                Assert.Equal((4, 4), (alternativas, minimo));
                return questoes ?? 20;
            });
    }

    [Fact]
    public void Deteccao_igual_ao_desenho_nao_gera_aviso()
    {
        List<IReadOnlyList<Circulo>> agrupados = [];

        Assert.Empty(Conferir(Documento(), agrupados: agrupados));

        // Só as bolhas de questões vão para o agrupamento (sem flags nem código).
        Assert.Equal(20 * 4, Assert.Single(agrupados).Count);
    }

    [Fact]
    public void Bolha_nao_detectada_leva_o_elemento_e_a_posicao()
    {
        var aviso = Assert.Single(Conferir(Documento(), a => a[1..]), a => a.Codigo == "bolha-nao-detectada");

        Assert.Equal(("g1", 400, 1600), (aviso.ElementoId, aviso.X, aviso.Y));
    }

    [Theory]
    [InlineData(2, 0, 0, false)]
    [InlineData(3, 0, 0, true)]
    [InlineData(0, 0, 3, false)]
    [InlineData(0, 0, 4, true)]
    public void Centro_ou_raio_deslocado(int dx, int dy, int dr, bool aviso)
    {
        var avisos = Conferir(
            Documento(),
            a => [new Circulo(a[0].X + dx, a[0].Y + dy, a[0].Raio + dr), .. a.Skip(1)]);

        Assert.Equal(aviso, avisos.Any(a => a.Codigo == "centro-deslocado"));
    }

    [Fact]
    public void Anel_longe_das_bolhas_e_fora_dos_textos_nao_e_previsto()
    {
        List<IReadOnlyList<Circulo>> agrupados = [];

        var avisos = Conferir(
            Documento(),
            a => [.. a, new Circulo(2000, 2000, 20), new Circulo(1700, 800, 20), new Circulo(a[0].X + 7, a[0].Y, 23)],
            agrupados: agrupados);

        Assert.Equal(
            [(2000, 2000), (407, 1600)],
            avisos.Where(a => a.Codigo == "anel-nao-previsto").Select(a => (a.X!.Value, a.Y!.Value)));
        // O anel dentro do texto fica fora do agrupamento; os outros, não.
        Assert.Equal((20 * 4) + 2, agrupados.Single().Count);
    }

    /// <summary>Uma letra do rótulo ou um algarismo do número podem parecer um anel; são do sistema.</summary>
    [Fact]
    public void Anel_dentro_de_rotulo_de_flag_ou_de_numero_de_questao_e_ignorado()
    {
        List<IReadOnlyList<Circulo>> agrupados = [];

        var avisos = Conferir(
            Documento(), a => [.. a, new Circulo(450, 900, 44), new Circulo(320, 1600, 14)], agrupados: agrupados);

        Assert.Empty(avisos);
        Assert.Equal(20 * 4, Assert.Single(agrupados).Count);
    }

    [Fact]
    public void Bolha_de_questao_dentro_de_uma_caixa_de_texto_continua_no_agrupamento()
    {
        List<IReadOnlyList<Circulo>> agrupados = [];
        var moldura = new ElementoCaixaDeTexto("m", 250, 1500, 1400, 1000, 3, string.Empty, 10);

        Assert.Empty(Conferir(Documento(moldura), agrupados: agrupados));
        Assert.Equal(20 * 4, agrupados.Single().Count);
    }

    [Theory]
    [InlineData(19)]
    [InlineData(null)]
    public void Quantidade_agrupada_diferente_ou_agrupamento_que_falha(int? questoes)
    {
        var documento = Documento();
        var geometria = Geometria(documento);

        var avisos = ConferenciaDoDesenho.Conferir(
            documento, geometria, [.. geometria.Circulos()], SemTextos, (_, _, _) => questoes);

        Assert.Equal("quantidades-da-deteccao", Assert.Single(avisos).Codigo);
    }

    [Fact]
    public void Sem_nenhum_elemento_grafico_o_alinhamento_e_fraco()
    {
        var avisos = Conferir(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo()));

        Assert.Equal("alinhamento-fraco", Assert.Single(avisos).Codigo);
    }

    [Theory]
    [InlineData("caixa sem borda e sem texto")]
    [InlineData("texto em branco")]
    [InlineData("retângulo sem traço")]
    [InlineData("linha sem traço")]
    public void Elemento_que_nao_gera_tinta_nao_silencia_o_alinhamento_fraco(string caso)
    {
        ElementoDoDesenho elemento = caso switch
        {
            "caixa sem borda e sem texto" => new ElementoCaixaDeTexto("e", 300, 700, 600, 100, 0, string.Empty, 10),
            "texto em branco" => new ElementoTexto("e", 300, 700, 600, 100, " \n ", 10),
            "retângulo sem traço" => new ElementoRetangulo("e", 300, 700, 600, 100, 0),
            _ => new ElementoLinha("e", 300, 700, 300, OrientacaoDaLinha.Horizontal, 0),
        };

        var avisos = Conferir(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo(), elemento));

        Assert.Equal("alinhamento-fraco", Assert.Single(avisos).Codigo);
    }

    [Theory]
    [InlineData("caixa só com borda")]
    [InlineData("caixa só com texto")]
    [InlineData("retângulo cinza")]
    [InlineData("linha")]
    [InlineData("logo")]
    public void Elemento_que_gera_tinta_silencia_o_alinhamento_fraco(string caso)
    {
        ElementoDoDesenho elemento = caso switch
        {
            "caixa só com borda" => new ElementoCaixaDeTexto("e", 1600, 700, 600, 100, 3, string.Empty, 10),
            "caixa só com texto" => new ElementoCaixaDeTexto("e", 1600, 700, 600, 100, 0, "Turma", 10),
            "retângulo cinza" => new ElementoRetangulo(
                "e", 1600, 700, 600, 100, 0, PreenchimentoDoRetangulo.Cinza),
            "linha" => new ElementoLinha("e", 1600, 700, 300, OrientacaoDaLinha.Horizontal, 4),
            _ => new ElementoLogo("e", 1600, 700, 300, 300, DonoDoLogo.Cliente),
        };

        var avisos = Conferir(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo(), elemento));

        Assert.DoesNotContain(avisos, a => a.Codigo == "alinhamento-fraco");
    }

    [Theory]
    [InlineData(60, false)]
    [InlineData(59, true)]
    public void Tinta_perto_da_margem(int x, bool aviso)
    {
        var linha = new ElementoLinha("l", x, 700, 300, OrientacaoDaLinha.Vertical, 4);

        var avisos = Conferir(Documento(linha));

        Assert.Equal(aviso, avisos.Any(a => a.Codigo == "perto-da-margem" && a.ElementoId == "l"));
    }

    [Fact]
    public void Bolha_perto_da_margem_tambem_avisa_uma_vez_por_elemento()
    {
        var documento = DesenhosDeTeste.Trocando(["g1"], DesenhosDeTeste.Grade(y: 2660), Titulo, DesenhosDeTeste.Codigo());

        var avisos = Conferir(documento);

        Assert.Equal("g1", Assert.Single(avisos, a => a.Codigo == "perto-da-margem").ElementoId);
    }

    private static readonly Guid Figura = Guid.Parse("7b1c9c0e-0000-4000-8000-000000000001");

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void Conferir_BolhaPerdidaOuDeslocada_DeveBloquearSoComFundoMarcaOuImagem(bool comFundo, bool bloqueante)
    {
        var documento = Documento();
        if (comFundo)
        {
            documento = documento with
            {
                Pagina = documento.Pagina with { Fundo = new FundoDaPagina(TipoDeFundo.Cor, "#ffffff") },
            };
        }

        var avisos = Conferir(documento, a => [new Circulo(a[1].X + 4, a[1].Y, a[1].Raio), .. a[2..]]);

        Assert.All(
            avisos.Where(a => a.Codigo is "bolha-nao-detectada" or "centro-deslocado"),
            a => Assert.Equal(bloqueante, a.Bloqueante));
        Assert.Equal(2, avisos.Count(a => a.Codigo is "bolha-nao-detectada" or "centro-deslocado"));
    }

    [Fact]
    public void Conferir_ComImagem_AnelDentroDelaNaoContaEOBloqueioVale()
    {
        var documento = Documento(new ElementoImagem("img", 1600, 2600, 400, 300, Figura));

        var avisos = Conferir(documento, a => [.. a[1..], new Circulo(1700, 2700, 23)]);

        Assert.DoesNotContain(avisos, a => a.Codigo == "anel-nao-previsto");
        Assert.True(Assert.Single(avisos, a => a.Codigo == "bolha-nao-detectada").Bloqueante);
    }

    [Theory]
    [InlineData("imagem", false)]
    [InlineData("#000000", false)]
    [InlineData("#eeeeee", true)]
    public void Conferir_SoImagemOuTexto_DeveContarAImagemEOTextoVisivelComoEstrutura(string unico, bool fraco)
    {
        ElementoDoDesenho extra = unico == "imagem"
            ? new ElementoImagem("img", 1600, 2600, 400, 300, Figura)
            : new ElementoTexto("t2", 1600, 2600, 400, 300, "a", 20, Cor: unico);
        var documento = DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo(), extra);

        var avisos = Conferir(documento);

        Assert.Equal(fraco, avisos.Any(a => a.Codigo == "alinhamento-fraco"));
    }

    [Fact]
    public void Conferir_CaixaDeTextoComTextoClaroEBorda_DeveContarABorda()
    {
        var caixa = new ElementoCaixaDeTexto("cx", 1600, 2600, 400, 300, 2, "a", 20, Cor: "#ffffff");

        var avisos = Conferir(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo(), caixa));

        Assert.DoesNotContain(avisos, a => a.Codigo == "alinhamento-fraco");
    }
}
