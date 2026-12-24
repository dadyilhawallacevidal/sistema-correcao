using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class ValidadorDeDesenhoTestes
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyList<Area>> SemTextos =
        new Dictionary<string, IReadOnlyList<Area>>();

    private static IReadOnlyList<ProblemaDeDesenho> Validar(
        DocumentoDesenho documento, Template? template = null, IReadOnlyDictionary<string, IReadOnlyList<Area>>? textos = null)
    {
        template ??= DesenhosDeTeste.Template();
        return ValidadorDeDesenho.Validar(documento, template, template.PerfilEfetivo(), textos ?? SemTextos);
    }

    private static DocumentoDesenho ComRaio(DocumentoDesenho documento, int raio)
        => documento with { Bolha = new BolhaDoDesenho(raio, 3) };

    private static void Tem(string codigo, IReadOnlyList<ProblemaDeDesenho> problemas, string? elementoId = null)
        => Assert.Contains(problemas, p => p.Codigo == codigo && (elementoId is null || p.ElementoId == elementoId));

    private static void NaoTem(string codigo, IReadOnlyList<ProblemaDeDesenho> problemas)
        => Assert.DoesNotContain(problemas, p => p.Codigo == codigo);

    private static Dictionary<string, IReadOnlyList<Area>> Linha(string id, Area area) => new() { [id] = [area] };

    [Fact]
    public void Desenho_minimo_valido_nao_tem_problemas()
    {
        Assert.Empty(Validar(DesenhosDeTeste.Padrao()));
        Assert.Empty(Validar(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo()), DesenhosDeTeste.Template(codigo: 10)));
    }

    [Theory]
    [InlineData("qr")]
    [InlineData("nome")]
    [InlineData("matricula")]
    [InlineData("turma")]
    [InlineData("unidade")]
    [InlineData("g1")]
    public void Componente_obrigatorio_ausente(string id)
        => Tem("componente-obrigatorio", Validar(DesenhosDeTeste.Trocando([id])));

    [Theory]
    [InlineData("#1f4e9c", false)]
    [InlineData("#e0569b", false)]
    [InlineData("#969696", false)]
    [InlineData("#b0b0b0", true)]
    [InlineData("#d0d0d0", true)]
    [InlineData("#ffff00", true)]
    public void Cor_de_bolha_clara_demais_e_problema(string cor, bool problema)
    {
        var problemas = Validar(DesenhosDeTeste.Trocando(["g1"], DesenhosDeTeste.Grade() with { CorBolha = cor }));

        if (problema)
        {
            Tem("cor-bolha-clara", problemas, "g1");
        }
        else
        {
            NaoTem("cor-bolha-clara", problemas);
        }
    }

    /// <summary>O fundo chega a 1,2 raio da própria bolha; de outra, não passa disso.</summary>
    [Fact]
    public void Fundo_da_numeracao_respeita_1_2_raio_das_bolhas()
    {
        var grade = DesenhosDeTeste.Grade() with { FundoNumeracao = FundoDaNumeracao.Cinza };

        NaoTem("folga-da-bolha", Validar(DesenhosDeTeste.Trocando(["g1"], grade)));
        // A segunda coluna com o fundo em cima das bolhas da primeira.
        Tem("folga-da-bolha", Validar(DesenhosDeTeste.Trocando(["g1"], grade with { PassoColuna = 390 })), "g1");
    }

    [Fact]
    public void Componente_obrigatorio_repetido()
    {
        Tem("componente-obrigatorio", Validar(DesenhosDeTeste.Padrao(DesenhosDeTeste.Qr(1500, 2800) with { Id = "qr2" })), "qr2");
        Tem(
            "componente-obrigatorio",
            Validar(DesenhosDeTeste.Padrao(DesenhosDeTeste.Campos()[0] with { Id = "nome2", Y = 560 })),
            "nome2");
        Tem(
            "componente-obrigatorio",
            Validar(
                DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo(), DesenhosDeTeste.Codigo(1400, 1300) with { Id = "cod2" }),
                DesenhosDeTeste.Template(codigo: 10)),
            "cod2");
    }

    [Theory]
    [InlineData(1, 11)]
    [InlineData(12, 1)]
    [InlineData(1, 1)]
    public void Numeracao_com_buraco_ou_repetida(int primeiraDaPrimeira, int primeiraDaSegunda)
    {
        var primeira = DesenhosDeTeste.Grade(colunas: 1, porColuna: 10, primeira: primeiraDaPrimeira);
        var segunda = DesenhosDeTeste.Grade("g2", x: 1200, colunas: 1, porColuna: 10, primeira: primeiraDaSegunda);

        var problemas = Validar(DesenhosDeTeste.Trocando(["g1"], primeira, segunda));

        if (primeiraDaPrimeira == 1 && primeiraDaSegunda == 11)
        {
            NaoTem("numeracao", problemas);
        }
        else
        {
            Tem("numeracao", problemas);
        }
    }

    [Fact]
    public void Quantidade_de_questoes_diferente_do_cadastro()
    {
        var problemas = Validar(DesenhosDeTeste.Padrao(), DesenhosDeTeste.Template(questoes: 21));

        Tem("quantidade-questoes", problemas);
        NaoTem("numeracao", problemas);
    }

    [Fact]
    public void Quantidade_de_alternativas_diferente_do_cadastro()
    {
        var grade = DesenhosDeTeste.Grade(alternativas: 5);

        Tem("quantidade-alternativas", Validar(DesenhosDeTeste.Trocando(["g1"], grade)), "g1");
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void Quantidade_de_flags_diferente_do_cadastro(int quantidade)
        => Tem("quantidade-flags", Validar(DesenhosDeTeste.Padrao(), DesenhosDeTeste.Template(flags: quantidade)), "f1");

    [Fact]
    public void Quantidade_de_codigo_faltando_ou_sobrando()
    {
        Tem("quantidade-codigo", Validar(DesenhosDeTeste.Padrao(), DesenhosDeTeste.Template(codigo: 10)));
        Tem("quantidade-codigo", Validar(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo())), "cod");
    }

    [Fact]
    public void Linha_de_codigo_incompleta()
    {
        var problemas = ValidadorDeDesenho.Validar(
            DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo()),
            DesenhosDeTeste.Template(codigo: 10),
            PerfilDeVersao.PerfilEfetivo("1.2", null, 7),
            SemTextos);

        Tem("linha-de-codigo-incompleta", problemas, "cod");
    }

    [Fact]
    public void Nome_de_flag_fora_de_ordem()
    {
        var quadro = DesenhosDeTeste.Flags(nomes: ["ausente", "abandono", "deficiente", "transferido"]);

        Tem("nome-de-flag", Validar(DesenhosDeTeste.Trocando(["f1"], quadro)), "f1");
    }

    [Theory]
    [InlineData(912, true)]
    [InlineData(913, false)]
    public void Flag_com_outra_bolha_na_mesma_altura(int yDoCodigo, bool problema)
    {
        // 0,6R com R = 20: 12 pontos.
        var documento = ComRaio(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo(y: yDoCodigo, passoY: 200)), 20);

        var problemas = Validar(documento, DesenhosDeTeste.Template(codigo: 10));

        if (problema)
        {
            Tem("flag-nao-isolada", problemas, "f1");
        }
        else
        {
            NaoTem("flag-nao-isolada", problemas);
        }
    }

    [Theory]
    [InlineData(46, false)]
    [InlineData(45, true)]
    public void Bolhas_a_menos_de_2_3_raios(int passo, bool problema)
    {
        var documento = ComRaio(DesenhosDeTeste.Trocando(["g1"], DesenhosDeTeste.Grade(passoAlternativa: passo)), 20);

        var problemas = Validar(documento);

        if (problema)
        {
            Tem("bolhas-proximas", problemas, "g1");
            Assert.Single(problemas, p => p.Codigo == "bolhas-proximas");
        }
        else
        {
            NaoTem("bolhas-proximas", problemas);
        }
    }

    [Theory]
    [InlineData(702, false)]
    [InlineData(701, true)]
    public void Linha_a_menos_de_1_6_raio(int x, bool problema)
    {
        // A última alternativa da 1ª coluna está em x = 670; 1,6R com R = 20 são 32 pontos.
        var linha = new ElementoLinha("l", x, 1550, 900, OrientacaoDaLinha.Vertical, 4);

        var problemas = Validar(ComRaio(DesenhosDeTeste.Padrao(linha), 20));

        if (problema)
        {
            Tem("folga-da-bolha", problemas, "l");
        }
        else
        {
            NaoTem("folga-da-bolha", problemas);
        }
    }

    [Fact]
    public void Borda_de_retangulo_pode_envolver_as_bolhas_mas_o_preenchimento_nao()
    {
        var moldura = new ElementoRetangulo("r", 250, 1500, 1350, 1000, 4);

        NaoTem("folga-da-bolha", Validar(DesenhosDeTeste.Padrao(moldura)));
        Tem(
            "folga-da-bolha",
            Validar(DesenhosDeTeste.Padrao(moldura with { Preenchimento = PreenchimentoDoRetangulo.Cinza })),
            "r");
        Tem("folga-da-bolha", Validar(DesenhosDeTeste.Padrao(moldura with { X = 370 })), "r");
    }

    [Fact]
    public void Borda_de_caixa_de_texto_e_glifos_contam_como_tinta()
    {
        var caixa = new ElementoCaixaDeTexto("c", 380, 1540, 320, 200, 2, "x", 10);

        Tem("folga-da-bolha", Validar(DesenhosDeTeste.Padrao(caixa)), "c");
        var texto = new ElementoTexto("t", 1600, 1500, 800, 600, "instruções", 10);
        NaoTem("folga-da-bolha", Validar(DesenhosDeTeste.Padrao(texto), textos: Linha("t", new Area(1700, 1600, 300, 40))));
        Tem(
            "folga-da-bolha",
            Validar(DesenhosDeTeste.Padrao(texto with { X = 300 }), textos: Linha("t", new Area(380, 1590, 300, 40))),
            "t");
    }

    [Fact]
    public void Numero_da_outra_coluna_perto_da_bolha_e_tinta()
    {
        // 2ª coluna começa em 400 + 400 = 800; os números dela ocupam de 687 a 761 e a 1ª coluna vai até 670.
        var grade = DesenhosDeTeste.Grade(passoColuna: 400);

        Tem("folga-da-bolha", Validar(DesenhosDeTeste.Trocando(["g1"], grade)), "g1");
    }

    [Fact]
    public void Campo_do_aluno_sobre_as_bolhas()
    {
        var campo = DesenhosDeTeste.Campos()[0] with { Y = 1600 };

        Tem("folga-da-bolha", Validar(DesenhosDeTeste.Trocando(["nome"], campo)), "nome");
    }

    [Fact]
    public void Logo_ocupa_a_caixa_do_elemento_ou_a_ajustada()
    {
        var logo = new ElementoLogo("lg", 700, 1500, 900, 900, DonoDoLogo.Cliente);

        Tem("folga-da-bolha", Validar(DesenhosDeTeste.Padrao(logo)), "lg");
        NaoTem("folga-da-bolha", Validar(DesenhosDeTeste.Padrao(logo), textos: Linha("lg", new Area(1600, 1500, 100, 100))));
    }

    [Theory]
    [InlineData("texto")]
    [InlineData("linha")]
    [InlineData("campo")]
    [InlineData("bolha")]
    public void Algo_na_regiao_do_qr(string tipo)
    {
        var (documento, textos) = tipo switch
        {
            "texto" => (
                DesenhosDeTeste.Padrao(new ElementoTexto("x", 600, 600, 300, 100, "a", 10)),
                Linha("x", new Area(610, 610, 30, 20))),
            "linha" => (DesenhosDeTeste.Padrao(new ElementoLinha("x", 50, 300, 200, OrientacaoDaLinha.Horizontal, 4)), null),
            "campo" => (DesenhosDeTeste.Trocando(["nome"], DesenhosDeTeste.Campos()[0] with { Id = "x", X = 600 }), null),
            _ => (DesenhosDeTeste.Padrao(DesenhosDeTeste.Flags("x", 650, 620, nomes: ["a"])), null),
        };

        Tem("regiao-do-qr", Validar(documento, textos: textos), "x");
    }

    [Theory]
    [InlineData(2475, 1000)]
    [InlineData(500, 3500)]
    public void Componente_fora_da_pagina(int x, int y)
    {
        var texto = new ElementoTexto("t", x, y, 100, 100, "a", 10);

        Tem("fora-da-pagina", Validar(DesenhosDeTeste.Padrao(texto)), "t");
    }

    [Fact]
    public void Bolha_ou_numero_fora_da_pagina()
    {
        Tem("fora-da-pagina", Validar(DesenhosDeTeste.Trocando(["g1"], DesenhosDeTeste.Grade(x: 100))), "g1");
        Tem("fora-da-pagina", Validar(DesenhosDeTeste.Trocando(["g1"], DesenhosDeTeste.Grade(y: 2700))), "g1");
    }

    [Theory]
    [InlineData("Marque assim ●")]
    [InlineData("○ errado")]
    [InlineData("◯")]
    [InlineData("⭕")]
    public void Caractere_em_forma_de_circulo_no_texto_ou_rotulo(string conteudo)
    {
        var caixa = new ElementoCaixaDeTexto("c", 1600, 700, 600, 200, 2, conteudo, 10);
        Tem("caractere-circular", Validar(DesenhosDeTeste.Padrao(caixa)), "c");

        var quadro = DesenhosDeTeste.Flags() with
        {
            Itens = [.. DesenhosDeTeste.Flags().Itens.Select(i => i with { Rotulo = conteudo })],
        };
        Tem("caractere-circular", Validar(DesenhosDeTeste.Trocando(["f1"], quadro)), "f1");
    }

    [Fact]
    public void Desenho_com_bolhas_demais_so_acusa_as_quantidades()
    {
        var grades = Enumerable.Range(0, 3)
            .Select(i => DesenhosDeTeste.Grade($"g{i}", colunas: 10, porColuna: 100, alternativas: 10))
            .ToArray<ElementoDoDesenho>();

        var problemas = Validar(DesenhosDeTeste.Trocando(["g1"], grades));

        Tem("quantidade-questoes", problemas);
        NaoTem("bolhas-proximas", problemas);
    }

    private static readonly Guid Imagem1 = Guid.Parse("7b1c9c0e-0000-4000-8000-000000000001");
    private static readonly Guid Imagem2 = Guid.Parse("7b1c9c0e-0000-4000-8000-000000000002");

    private static ElementoImagem Figura(
        Guid? imagem = null, string id = "img", int x = 1500, int y = 800, int largura = 200, int altura = 200)
        => new(id, x, y, largura, altura, imagem ?? Imagem1);

    private static Dictionary<Guid, DimensoesDeImagem> Existentes(params (Guid Id, int Lado)[] imagens)
        => imagens.ToDictionary(i => i.Id, i => new DimensoesDeImagem(i.Lado, i.Lado));

    private static IReadOnlyList<ProblemaDeDesenho> ValidarImagens(
        DocumentoDesenho documento, Dictionary<Guid, DimensoesDeImagem>? imagens = null, int? percentil = null)
    {
        var template = DesenhosDeTeste.Template();
        return ValidadorDeDesenho.Validar(documento, template, template.PerfilEfetivo(), SemTextos, imagens, percentil);
    }

    private static DocumentoDesenho ComFundo(FundoDaPagina fundo)
    {
        var documento = DesenhosDeTeste.Padrao();
        return documento with { Pagina = documento.Pagina with { Fundo = fundo } };
    }

    [Theory]
    [InlineData("#ffffff", false)]
    [InlineData("#f0f0f0", false)]
    [InlineData("#e0e0e0", true)]
    [InlineData("#000000", true)]
    public void Validar_FundoEmCor_DeveExigirLuminanciaDe85PorCento(string cor, bool escuro)
    {
        var problemas = ValidarImagens(ComFundo(new FundoDaPagina(TipoDeFundo.Cor, cor)));

        Assert.Equal(escuro, problemas.Any(p => p.Codigo == "fundo-escuro"));
    }

    [Theory]
    [InlineData(152, true)]
    [InlineData(153, false)]
    [InlineData(255, false)]
    [InlineData(null, false)]
    public void Validar_CamadaCompostaEscura_DeveAcusarAbaixoDoPercentil153(int? percentil, bool escuro)
    {
        var problemas = ValidarImagens(DesenhosDeTeste.Padrao(), percentil: percentil);

        Assert.Equal(escuro, problemas.Any(p => p.Codigo == "fundo-escuro"));
    }

    [Fact]
    public void Validar_FundoEscuroEComposicaoEscura_DeveAcusarUmaVez()
        => Assert.Single(
            ValidarImagens(ComFundo(new FundoDaPagina(TipoDeFundo.Cor, "#000000")), percentil: 0),
            p => p.Codigo == "fundo-escuro");

    [Fact]
    public void Validar_ReferenciaSemImagem_DeveAcusarCadaLugar()
    {
        var documento = DesenhosDeTeste.Padrao(Figura(Imagem1));
        documento = documento with
        {
            Pagina = documento.Pagina with
            {
                Fundo = new FundoDaPagina(TipoDeFundo.Imagem, ImagemId: Imagem1, Opacidade: 0.3),
                MarcaDagua = new MarcaDagua(Imagem2),
            },
        };

        var semNenhuma = ValidarImagens(documento).Where(p => p.Codigo == "imagem-ausente").ToList();
        var sohAPrimeira = ValidarImagens(documento, Existentes((Imagem1, 100)))
            .Where(p => p.Codigo == "imagem-ausente").ToList();

        Assert.Equal([null, null, "img"], semNenhuma.Select(p => p.ElementoId));
        Assert.Single(sohAPrimeira);
        Assert.DoesNotContain(
            ValidarImagens(documento, Existentes((Imagem1, 100), (Imagem2, 100))), p => p.Codigo == "imagem-ausente");
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Validar_ImagensDistintasAcimaDe30Megapixels_DeveAcusar(int quantas, bool excessivas)
    {
        var ids = Enumerable.Range(1, quantas).Select(i => new Guid(i, 0, 0, new byte[8])).ToList();
        // Repetir a mesma imagem não conta duas vezes.
        var figuras = ids.Append(ids[0])
            .Select((id, i) => Figura(id, $"img{i}", 1400 + (i * 210), 800))
            .ToArray<ElementoDoDesenho>();

        var problemas = ValidarImagens(DesenhosDeTeste.Padrao(figuras), Existentes([.. ids.Select(id => (id, 2480))]));

        Assert.Equal(excessivas, problemas.Any(p => p.Codigo == "imagens-excessivas"));
    }

    [Fact]
    public void Validar_Imagem_DeveContarAsRegrasDeTintaPelaCaixaDesenhada()
    {
        // Sobre a primeira flag (400, 900); a caixa ajustada informada pelo desenhista fica longe dela.
        var figura = Figura(x: 420, y: 850, largura: 600, altura: 100);
        var documento = DesenhosDeTeste.Padrao(figura);
        var imagens = Existentes((Imagem1, 100));
        var template = DesenhosDeTeste.Template();

        var inteira = ValidadorDeDesenho.Validar(documento, template, template.PerfilEfetivo(), SemTextos, imagens);
        var ajustada = ValidadorDeDesenho.Validar(
            documento, template, template.PerfilEfetivo(), Linha("img", new Area(670, 850, 100, 100)), imagens);

        Tem("folga-da-bolha", inteira, "img");
        NaoTem("folga-da-bolha", ajustada);
        Tem("regiao-do-qr", ValidarImagens(DesenhosDeTeste.Padrao(Figura(x: 600, y: 600)), imagens), "img");
        Tem("fora-da-pagina", ValidarImagens(DesenhosDeTeste.Padrao(Figura(x: 2400)), imagens), "img");
    }

    [Theory]
    [InlineData("#000000")]
    [InlineData("#e6e6e6")]
    [InlineData("#fafafa")]
    [InlineData("#ffffff")]
    public void Validar_TextoQuaseBranco_DeveContinuarSujeitoAFolgaDaBolha(string cor)
    {
        var texto = new ElementoTexto("t", 300, 860, 300, 100, "a", 10, Cor: cor);
        var caixa = new ElementoCaixaDeTexto("cx", 300, 1040, 300, 100, 3, "a", 10, Cor: cor);
        var documento = DesenhosDeTeste.Padrao(texto, caixa);
        Dictionary<string, IReadOnlyList<Area>> glifos = new()
        {
            ["t"] = [new Area(380, 880, 40, 40)],
            ["cx"] = [new Area(380, 1070, 40, 40)],
        };
        var template = DesenhosDeTeste.Template();

        var problemas = ValidadorDeDesenho.Validar(documento, template, template.PerfilEfetivo(), glifos);

        // Pintado por cima de uma bolha ou de um anel, o branco também apaga: a cor só tira o texto do alinhamento.
        Assert.Contains(problemas, p => p.Codigo == "folga-da-bolha" && p.ElementoId == "t");
        Assert.Equal(5, CaixasDeTinta.Listar(documento, glifos).Count(t => t.ElementoId == "cx"));
    }
}
