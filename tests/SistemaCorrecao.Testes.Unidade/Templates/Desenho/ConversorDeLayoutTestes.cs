using OmrEngine.Layouts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Conversão dos layouts embutidos do motor (research R9, SC-004).</summary>
public sealed class ConversorDeLayoutTestes
{
    private static readonly MotorDoDesenho Motor = new();

    public static TheoryData<string> LayoutsDeProva()
        => [.. EmbeddedLayoutRepository.Padrao.ListarChaves()
            .Where(c => RegrasTemplate.VersoesComPerfil.Contains(EmbeddedLayoutRepository.Padrao.Carregar(c).Versao))
            .Order(StringComparer.Ordinal)];

    [Fact]
    public void Sao_dezoito_os_layouts_embutidos_de_prova() => Assert.Equal(18, LayoutsDeProva().Count);

    [Theory]
    [MemberData(nameof(LayoutsDeProva))]
    public void Reproduz_as_bolhas_com_ate_2_pontos_e_nenhum_problema_bloqueante(string chave)
    {
        var (original, versao) = Geometria(chave);

        var documento = ConversorDeLayout.Converter(original, []);

        var template = DesenhosDeTeste.Template(
            original.Questoes.Count, original.Questoes.Max(q => q.Alternativas.Count), original.Flags.Count,
            original.Codigo.Count, versao);
        var perfil = template.PerfilEfetivo();
        var problemas = ValidadorDeDesenho.Validar(
            documento, template, perfil, new DesenhistaDeMaster().MedirTextos(documento)).ToList();
        if (Motor.VerificarAgrupamento(documento, template.QtdAlternativas) is { } agrupamento)
        {
            problemas.Add(agrupamento);
        }

        Assert.True(problemas.Count == 0, string.Join(Environment.NewLine, problemas));

        // Um template importado publica sem edição: há estrutura para o alinhamento. A moldura fica de fora porque o
        // QR destes layouts começa em (100, 100), e ela cruzaria a região.
        var linha = Assert.Single(documento.Elementos.OfType<ElementoLinha>());
        Assert.Equal((118, 800, 2244), (linha.X, linha.Y, linha.Comprimento));
        Assert.DoesNotContain(documento.Elementos, e => e is ElementoRetangulo);

        var gerada = GeometriaDoDesenho.Bolhas(documento, perfil);
        Assert.Equal(original.Questoes.Select(q => q.Numero), gerada.Questoes.Select(q => q.Numero));
        foreach (var (esperada, obtida) in original.Questoes.Zip(gerada.Questoes))
        {
            Assert.Equal(esperada.Alternativas.Count, obtida.Alternativas.Count);
            Assert.All(esperada.Alternativas.Zip(obtida.Alternativas), p => Perto(p.First, p.Second));
        }

        Assert.Equal(original.Flags.Select(f => f.Nome), gerada.Flags.Select(f => f.Nome));
        Assert.All(original.Flags.Zip(gerada.Flags), p => Perto(p.First.Bolha, p.Second.Bolha));
        Assert.Equal(original.Codigo.Select(c => c.Letra), gerada.Codigo.Select(c => c.Letra));
        Assert.All(original.Codigo.Zip(gerada.Codigo), p => Perto(p.First.Bolha, p.Second.Bolha));

        // O QR é a região do layout; as grades saem inferidas, não uma por questão.
        var qr = Assert.Single(documento.Elementos.OfType<ElementoQr>());
        Assert.Equal((original.Qr.X, original.Qr.Y), (qr.X, qr.Y));
        Assert.True(documento.Elementos.Count < original.Questoes.Count, $"{documento.Elementos.Count} componentes");
        Assert.DoesNotContain(documento.Elementos, e => e is ElementoTexto or ElementoCaixaDeTexto or ElementoLogo);
        // O documento convertido é aceito pelo esquema (o PUT seguinte não pode recusá-lo).
        using var json = System.Text.Json.JsonDocument.Parse(EsquemaDoDesenho.Serializar(documento));
        Assert.Empty(EsquemaDoDesenho.Ler(json.RootElement).Erros);
    }

    /// <summary>Só com a estrutura acrescentada, o cartão torto é lido como foi preenchido.</summary>
    [Theory]
    [MemberData(nameof(LayoutsDeProva))]
    public void Cartao_convertido_publica_e_e_lido_sem_divergencia(string chave)
    {
        var (original, versao) = Geometria(chave);
        var documento = ConversorDeLayout.Converter(original, []);
        var template = DesenhosDeTeste.Template(
            original.Questoes.Count, original.Questoes.Max(q => q.Alternativas.Count), original.Flags.Count,
            original.Codigo.Count, versao);

        var cartao = CartaoSintetico.Renderizar(documento, template);

        Assert.DoesNotContain(cartao.Avisos, a => a.Codigo == CodigosDeAviso.AlinhamentoFraco);
        CartaoSintetico.LerEConferir(
            cartao, documento, Preenchimento.Variado(cartao.Geometria), new Digitalizacao(0.98, 1.2, 40, -30));
    }

    [Fact]
    public void As_posicoes_gravadas_valem_so_para_os_campos_do_aluno()
    {
        var (geometria, _) = Geometria("semed-manaus/32");
        Posicao[] gravadas =
        [
            new(CampoDoCartao.Qr, new Area(150, 150, 300, 300), null),
            new(CampoDoCartao.Nome, new Area(800, 200, 1500, 80), 14),
        ];

        var documento = ConversorDeLayout.Converter(geometria, gravadas);

        var qr = Assert.Single(documento.Elementos.OfType<ElementoQr>());
        Assert.Equal((geometria.Qr.X, geometria.Qr.Largura), (qr.X, qr.Largura));
        var campos = documento.Elementos.OfType<ElementoCampoAluno>().ToDictionary(c => c.Campo);
        Assert.Equal(4, campos.Count);
        Assert.Equal((800, 200, 1500, 80, 14), Medidas(campos[CampoDoCartao.Nome]));
        Assert.Equal((700, 270, 700, 60, 11), Medidas(campos[CampoDoCartao.Matricula]));

        static (int, int, int, int, int) Medidas(ElementoCampoAluno c) => (c.X, c.Y, c.Largura, c.Altura, c.TamanhoFonte);
    }

    [Theory]
    [InlineData(100, 100, 300, 300)]
    [InlineData(2000, 1500, 1200, 1200)]
    public void A_regiao_do_qr_fica_nos_limites_do_desenho(int largura, int altura, int esperadaLargura, int esperadaAltura)
    {
        var geometria = new GeometriaGerada(23, [], [], [], new Area(100, 100, largura, altura));

        var qr = ConversorDeLayout.Converter(geometria, []).Elementos.OfType<ElementoQr>().Single();

        Assert.Equal((esperadaLargura, esperadaAltura), (qr.Largura, qr.Altura));
    }

    [Theory]
    [InlineData(9, 14)]
    [InlineData(23.4, 23)]
    [InlineData(60, 44)]
    public void O_raio_e_arredondado_e_limitado(double raio, int esperado)
    {
        var geometria = new GeometriaGerada(raio, [], [], [], new Area(100, 100, 540, 540));

        Assert.Equal(esperado, ConversorDeLayout.Converter(geometria, []).Bolha.Raio);
    }

    /// <summary>Passo entre linhas de 84,5 ao longo de 20 questões: a grade é dividida para não passar de 2 pontos.</summary>
    [Fact]
    public void Divide_a_grade_quando_o_passo_inteiro_nao_alcanca_a_tolerancia()
    {
        var questoes = Enumerable.Range(0, 20)
            .Select(l => new QuestaoGerada(l + 1,
                [.. Enumerable.Range(0, 4).Select(a => new Circulo(400 + (a * 90), 1000 + (l * 84.5), 23))]))
            .ToList();
        var geometria = new GeometriaGerada(23, questoes, [], [], new Area(100, 100, 540, 540));

        var documento = ConversorDeLayout.Converter(geometria, []);

        var grades = documento.Elementos.OfType<ElementoGradeDeQuestoes>().ToList();
        Assert.True(grades.Count > 1);
        var obtidas = GeometriaDoDesenho.Questoes(documento);
        Assert.Equal(questoes.Select(q => q.Numero), obtidas.Select(q => q.Numero));
        Assert.All(
            questoes.SelectMany(q => q.Alternativas).Zip(obtidas.SelectMany(q => q.Alternativas)),
            p => Perto(p.First, p.Second));
    }

    [Fact]
    public void Colunas_vizinhas_viram_uma_grade_com_numeracao_continuada_e_ultima_incompleta()
    {
        var questoes = Enumerable.Range(0, 25)
            .Select(i => new QuestaoGerada(i + 1,
                [.. Enumerable.Range(0, 5).Select(a => new Circulo(
                    300 + (i / 10 * 700) + (a * 80), 1500 + (i % 10 * 90), 23))]))
            .ToList();
        var geometria = new GeometriaGerada(23, questoes, [], [], new Area(100, 100, 540, 540));

        var grade = Assert.Single(
            ConversorDeLayout.Converter(geometria, []).Elementos.OfType<ElementoGradeDeQuestoes>());

        Assert.Equal((3, 10, 25, 1, 5), (grade.Colunas, grade.QuestoesPorColuna, grade.TotalDeQuestoes,
            grade.PrimeiraQuestao, grade.Alternativas));
        Assert.Equal((300, 1500, 80, 90, 700), (grade.X, grade.Y, grade.PassoAlternativa, grade.PassoQuestao, grade.PassoColuna));
        Assert.True(grade.Numeracao);
    }

    /// <summary>Colunas coladas: o número invadiria a folga da coluna anterior e não é impresso.</summary>
    /// <summary>Visto num layout real: a alternativa A de um trecho da coluna fica um ponto à esquerda.</summary>
    [Fact]
    public void A_bolha_um_ponto_aquem_da_reconstruida_nao_tira_a_numeracao()
    {
        var questoes = Enumerable.Range(0, 6)
            .Select(l => new QuestaoGerada(l + 1,
                [.. new[] { -1.0, 83, 167 }.Select(x => new Circulo(1989 + x, 2414 + (l * 85), 22.75))]))
            .ToList();
        var geometria = new GeometriaGerada(22.75, questoes, [], [], new Area(100, 100, 540, 540));

        var documento = ConversorDeLayout.Converter(geometria, []);

        var grade = Assert.Single(documento.Elementos.OfType<ElementoGradeDeQuestoes>());
        Assert.True(grade.Numeracao);
    }

    [Fact]
    public void Sem_espaco_nao_ha_numero_nem_rotulo_sobre_bolha()
    {
        var questoes = Enumerable.Range(0, 8)
            .Select(i => new QuestaoGerada(i + 1,
                [.. Enumerable.Range(0, 4).Select(a => new Circulo(
                    300 + (i / 4 * 300) + (a * 60), 1500 + (i % 4 * 90), 23))]))
            .ToList();
        FlagGerada[] flags = [new("ausente", new Circulo(300, 900, 23))];
        CodigoGerado[] codigo = [.. "ABCDE".Select((letra, i) => new CodigoGerado(letra, new Circulo(500 + (i * 70), 940, 23)))];
        var geometria = new GeometriaGerada(23, questoes, flags, codigo, new Area(100, 100, 540, 540));

        var documento = ConversorDeLayout.Converter(geometria, []);

        Assert.All(documento.Elementos.OfType<ElementoGradeDeQuestoes>(), g => Assert.False(g.Numeracao));
        var quadro = Assert.Single(documento.Elementos.OfType<ElementoQuadroDeFlags>());
        Assert.True(quadro.LarguraRotulo < ElementoQuadroDeFlags.LarguraRotuloPadrao);
        Assert.Equal("Ausente", Assert.Single(quadro.Itens).Rotulo);
        var elemento = Assert.Single(documento.Elementos.OfType<ElementoCodigoDeficiencia>());
        Assert.Equal((500, 940, 70), (elemento.X, elemento.Y, elemento.PassoX));
    }

    [Fact]
    public void Com_o_qr_dentro_da_margem_entram_a_moldura_e_a_linha_do_desenho_novo()
    {
        var geometria = new GeometriaGerada(23, [], [], [], new Area(150, 150, 540, 540));

        var documento = ConversorDeLayout.Converter(geometria, []);

        var moldura = Assert.Single(documento.Elementos.OfType<ElementoRetangulo>());
        Assert.Equal(new ElementoRetangulo("moldura", 118, 118, 2244, 3272, 4), moldura);
        var linha = Assert.Single(documento.Elementos.OfType<ElementoLinha>());
        Assert.Equal(new ElementoLinha("linha", 118, 800, 2244, OrientacaoDaLinha.Horizontal, 4), linha);
    }

    /// <summary>Uma bolha junto da borda esquerda (na altura da linha ou não) ou um QR alto, que a linha cruza.</summary>
    [Theory]
    [InlineData(150, 830, 540, false, false)]
    [InlineData(150, 1500, 540, false, true)]
    [InlineData(1200, 830, 540, true, false)]
    [InlineData(1200, 1500, 800, true, false)]
    public void Estrutura_que_cruzaria_bolha_ou_qr_e_omitida(
        int bolhaX, int bolhaY, int alturaDoQr, bool temMoldura, bool temLinha)
    {
        var questao = new QuestaoGerada(1, [new Circulo(bolhaX, bolhaY, 23), new Circulo(bolhaX + 90, bolhaY, 23)]);
        var geometria = new GeometriaGerada(23, [questao], [], [], new Area(150, 150, 540, alturaDoQr));

        var documento = ConversorDeLayout.Converter(geometria, []);

        Assert.Equal(temMoldura, documento.Elementos.Any(e => e is ElementoRetangulo));
        Assert.Equal(temLinha, documento.Elementos.Any(e => e is ElementoLinha));
    }

    private static (GeometriaGerada Geometria, string Versao) Geometria(string chave)
    {
        var layout = EmbeddedLayoutRepository.Padrao.Carregar(chave);
        return (Motor.LerGeometria(TemplateLayoutJson.Serializar(layout)), layout.Versao);
    }

    private static void Perto(Circulo esperada, Circulo obtida)
    {
        var distancia = Math.Sqrt(Math.Pow(esperada.X - obtida.X, 2) + Math.Pow(esperada.Y - obtida.Y, 2));
        Assert.True(distancia <= ConversorDeLayout.Tolerancia, $"{distancia:0.00} pontos em {esperada}");
    }

    [Fact]
    public void Converter_SemEstrutura_DeveOmitirMolduraELinhaEEmitirAVersao2()
    {
        var (original, _) = Geometria(EmbeddedLayoutRepository.Padrao.ListarChaves().Order(StringComparer.Ordinal).First(
            c => RegrasTemplate.VersoesComPerfil.Contains(EmbeddedLayoutRepository.Padrao.Carregar(c).Versao)));

        var sem = ConversorDeLayout.Converter(original, [], estrutura: false);

        Assert.Equal(2, sem.VersaoEsquema);
        Assert.DoesNotContain(sem.Elementos, e => e is ElementoLinha or ElementoRetangulo);
        var estrutura = ConversorDeLayout.EstruturaDeAlinhamento(original, sem.Bolha.Raio);
        // Os quadros têm listas, que o record compara por referência: compare o JSON.
        Assert.Equal(
            EsquemaDoDesenho.Serializar(ConversorDeLayout.Converter(original, [])),
            EsquemaDoDesenho.Serializar(sem with { Elementos = [.. sem.Elementos, .. estrutura] }));
    }
}
