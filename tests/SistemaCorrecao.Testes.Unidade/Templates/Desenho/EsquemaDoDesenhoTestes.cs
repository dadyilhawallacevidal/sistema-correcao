using System.Text.Json;
using System.Text.Json.Nodes;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class EsquemaDoDesenhoTestes
{
    private const string Exemplo = """
        {
          "versaoEsquema": 1,
          "pagina": { "largura": 2480, "altura": 3508 },
          "bolha": { "raio": 23, "espessura": 3 },
          "elementos": [
            { "id": "qr", "tipo": "Qr", "x": 100, "y": 100, "largura": 540, "altura": 540 },
            { "id": "nome", "tipo": "CampoAluno", "campo": "Nome", "x": 700, "y": 180, "largura": 1600, "altura": 70, "tamanhoFonte": 11 },
            { "id": "g1", "tipo": "GradeDeQuestoes", "x": 306, "y": 2074, "colunas": 2, "questoesPorColuna": 20,
              "primeiraQuestao": 1, "alternativas": 4, "passoAlternativa": 84, "passoQuestao": 85, "passoColuna": 561,
              "numeracao": true, "letraNaBolha": false, "cabecalhoDeLetras": true },
            { "id": "f1", "tipo": "QuadroDeFlags", "x": 192, "y": 1110, "passoY": 85, "larguraRotulo": 500,
              "itens": [ { "nome": "ausente", "rotulo": "Ausente" }, { "nome": "deficiente", "rotulo": "Deficiente" } ] }
          ]
        }
        """;

    private static JsonElement Json(string texto) => JsonDocument.Parse(texto).RootElement;

    private static JsonElement Alterado(Action<JsonObject> mudanca)
    {
        var raiz = JsonNode.Parse(Exemplo)!.AsObject();
        mudanca(raiz);
        return Json(raiz.ToJsonString());
    }

    private static JsonObject Elemento(JsonObject raiz, int indice) => raiz["elementos"]![indice]!.AsObject();

    private static void Erro(Action<JsonObject> mudanca, string caminho)
    {
        var resultado = EsquemaDoDesenho.Ler(Alterado(mudanca));

        Assert.Null(resultado.Documento);
        Assert.Contains(caminho, resultado.Erros.Keys);
    }

    [Fact]
    public void Le_o_exemplo_do_contrato_com_os_tipos_de_cada_elemento()
    {
        var resultado = EsquemaDoDesenho.Ler(Json(Exemplo));

        Assert.Empty(resultado.Erros);
        var documento = resultado.Documento!;
        Assert.Equal((23, 3), (documento.Bolha.Raio, documento.Bolha.Espessura));
        Assert.Collection(
            documento.Elementos,
            e => Assert.Equal(new ElementoQr("qr", 100, 100, 540, 540), e),
            e => Assert.Equal(new ElementoCampoAluno("nome", 700, 180, CampoDoCartao.Nome, 1600, 70, 11), e),
            e =>
            {
                var grade = Assert.IsType<ElementoGradeDeQuestoes>(e);
                Assert.Equal((2, 20, 40, true, true), (grade.Colunas, grade.QuestoesPorColuna, grade.TotalDeQuestoes, grade.Numeracao, grade.CabecalhoDeLetras));
                Assert.Null(grade.Quantidade);
            },
            e =>
            {
                var quadro = Assert.IsType<ElementoQuadroDeFlags>(e);
                Assert.Equal((500, "Deficiente"), (quadro.LarguraRotulo, quadro.Itens[1].Rotulo));
            });
    }

    [Fact]
    public void Usa_os_padroes_quando_os_campos_sao_omitidos()
    {
        var documento = EsquemaDoDesenho.Ler(Json("""
            { "versaoEsquema": 1, "pagina": { "largura": 2480, "altura": 3508 }, "elementos": [
              { "id": "r", "tipo": "Retangulo", "x": 1, "y": 1, "largura": 50, "altura": 50, "espessura": 2 },
              { "id": "c", "tipo": "CodigoDeficiencia", "x": 1, "y": 1, "passoX": 80, "passoY": 80 },
              { "id": "g", "tipo": "GradeDeQuestoes", "x": 1, "y": 1, "colunas": 1, "questoesPorColuna": 1, "primeiraQuestao": 1,
                "alternativas": 2, "passoAlternativa": 80, "passoQuestao": 80, "passoColuna": 80 },
              { "id": "t", "tipo": "Texto", "x": 1, "y": 1, "largura": 500, "altura": 100, "texto": "a", "tamanhoFonte": 10 }
            ] }
            """)).Documento!;

        Assert.Equal((BolhaDoDesenho.RaioPadrao, BolhaDoDesenho.EspessuraPadrao), (documento.Bolha.Raio, documento.Bolha.Espessura));
        Assert.Equal(PreenchimentoDoRetangulo.Nenhum, Assert.IsType<ElementoRetangulo>(documento.Elementos[0]).Preenchimento);
        Assert.True(Assert.IsType<ElementoCodigoDeficiencia>(documento.Elementos[1]).Rotulos);
        var grade = Assert.IsType<ElementoGradeDeQuestoes>(documento.Elementos[2]);
        Assert.Equal((true, false, false), (grade.Numeracao, grade.LetraNaBolha, grade.CabecalhoDeLetras));
        var texto = Assert.IsType<ElementoTexto>(documento.Elementos[3]);
        Assert.Equal((false, AlinhamentoDoTexto.Esquerda), (texto.Negrito, texto.Alinhamento));
    }

    [Fact]
    public void Grava_e_le_de_volta_todos_os_tipos_mesmo_com_o_tipo_fora_de_ordem()
    {
        var documento = DesenhosDeTeste.Padrao(
            new ElementoRetangulo("r", 1, 2, 30, 40, 3, PreenchimentoDoRetangulo.Cinza),
            new ElementoCaixaDeTexto("cx", 1, 2, 300, 200, 0, "olá\nmundo", 12, true, AlinhamentoDoTexto.Direita),
            new ElementoLinha("l", 1, 2, 100, OrientacaoDaLinha.Vertical, 4),
            new ElementoTexto("t", 1, 2, 300, 100, "título", 20, false, AlinhamentoDoTexto.Centro),
            new ElementoLogo("lg", 1, 2, 200, 200, DonoDoLogo.Empresa),
            DesenhosDeTeste.Codigo());
        var json = EsquemaDoDesenho.Serializar(documento);
        // O jsonb reordena as chaves: o "tipo" deixa de ser a primeira.
        var reordenado = JsonNode.Parse(json)!.AsObject();
        foreach (var item in reordenado["elementos"]!.AsArray())
        {
            var objeto = item!.AsObject();
            var tipo = objeto["tipo"]!.DeepClone();
            objeto.Remove("tipo");
            objeto["tipo"] = tipo;
        }

        var lido = EsquemaDoDesenho.Desserializar(reordenado.ToJsonString());

        Assert.Equal(json, EsquemaDoDesenho.Serializar(lido));
        Assert.Contains("\"alinhamento\":\"direita\"", json);
        Assert.Contains("\"preenchimento\":\"cinza\"", json);
        Assert.Contains("\"orientacao\":\"vertical\"", json);
        Assert.Contains("\"dono\":\"Empresa\"", json);
        Assert.Empty(EsquemaDoDesenho.Ler(Json(json)).Erros);
    }

    [Theory]
    [InlineData("versaoEsquema", "3", "documento.versaoEsquema")]
    [InlineData("versaoEsquema", "0", "documento.versaoEsquema")]
    [InlineData("versaoEsquema", "null", "documento.versaoEsquema")]
    [InlineData("pagina", """{ "largura": 2000, "altura": 3508 }""", "documento.pagina.largura")]
    [InlineData("bolha", """{ "raio": 45 }""", "documento.bolha.raio")]
    [InlineData("bolha", """{ "raio": 13 }""", "documento.bolha.raio")]
    [InlineData("bolha", """{ "raio": 23.5 }""", "documento.bolha.raio")]
    [InlineData("bolha", """{ "raio": 23, "espessura": 1 }""", "documento.bolha.espessura")]
    [InlineData("bolha", """{ "raio": 20, "espessura": 6 }""", "documento.bolha.espessura")]
    [InlineData("elementos", "{}", "documento.elementos")]
    public void Recusa_a_raiz_fora_do_esquema(string campo, string valor, string caminho)
        => Erro(raiz => raiz[campo] = JsonNode.Parse(valor), caminho);

    [Theory]
    [InlineData(0, "tipo", "\"Circulo\"", "documento.elementos[0].tipo")]
    [InlineData(0, "id", "\"com espaço\"", "documento.elementos[0].id")]
    [InlineData(1, "id", "\"qr\"", "documento.elementos[1].id")]
    [InlineData(0, "id", "\"qr\\n\"", "documento.elementos[0].id")]
    [InlineData(0, "x", "100.5", "documento.elementos[0].x")]
    [InlineData(0, "x", "\"100\"", "documento.elementos[0].x")]
    [InlineData(0, "largura", "299", "documento.elementos[0].largura")]
    [InlineData(0, "altura", "1201", "documento.elementos[0].altura")]
    [InlineData(1, "campo", "\"Qr\"", "documento.elementos[1].campo")]
    [InlineData(1, "tamanhoFonte", "25", "documento.elementos[1].tamanhoFonte")]
    [InlineData(2, "alternativas", "11", "documento.elementos[2].alternativas")]
    [InlineData(2, "colunas", "11", "documento.elementos[2].colunas")]
    [InlineData(2, "questoesPorColuna", "101", "documento.elementos[2].questoesPorColuna")]
    [InlineData(2, "primeiraQuestao", "201", "documento.elementos[2].primeiraQuestao")]
    [InlineData(2, "quantidade", "20", "documento.elementos[2].quantidade")]
    [InlineData(2, "quantidade", "41", "documento.elementos[2].quantidade")]
    [InlineData(2, "numeracao", "1", "documento.elementos[2].numeracao")]
    [InlineData(3, "itens", "[]", "documento.elementos[3].itens")]
    [InlineData(3, "itens", """[ { "rotulo": "x" } ]""", "documento.elementos[3].itens[0].nome")]
    public void Recusa_o_elemento_fora_do_esquema_pelo_caminho(int indice, string campo, string valor, string caminho)
        => Erro(raiz => Elemento(raiz, indice)[campo] = JsonNode.Parse(valor), caminho);

    [Fact]
    public void Aceita_a_ultima_coluna_incompleta()
        => Assert.Empty(EsquemaDoDesenho.Ler(Alterado(r => Elemento(r, 2)["quantidade"] = 21)).Erros);

    [Fact]
    public void Exige_os_campos_obrigatorios()
    {
        Erro(r => Elemento(r, 0).Remove("largura"), "documento.elementos[0].largura");
        Erro(r => r.Remove("elementos"), "documento.elementos");
        Erro(r => Elemento(r, 2)["passoColuna"] = null, "documento.elementos[2].passoColuna");
    }

    [Fact]
    public void Limita_a_quantidade_de_componentes_e_a_soma_dos_textos()
    {
        Erro(
            r => r["elementos"] = new JsonArray([.. Enumerable.Range(0, 201)
                .Select(i => JsonNode.Parse($$"""{ "id": "l{{i}}", "tipo": "Linha", "x": 1, "y": 1, "comprimento": 9, "espessura": 1, "orientacao": "vertical" }"""))]),
            "documento.elementos");
        Erro(
            r => r["elementos"] = new JsonArray([.. Enumerable.Range(0, 11)
                .Select(i => JsonNode.Parse($$"""{ "id": "t{{i}}", "tipo": "Texto", "x": 1, "y": 1, "largura": 50, "altura": 50, "texto": "{{new string('a', 2000)}}", "tamanhoFonte": 10 }"""))]),
            "documento.elementos");
    }

    [Fact]
    public void Documento_que_nao_e_objeto_e_recusado()
        => Assert.Contains("documento", EsquemaDoDesenho.Ler(Json("[]")).Erros.Keys);

    /// <summary>A chave em outra caixa não é a chave: não passa sem conferência nem vale na leitura.</summary>
    [Fact]
    public void Chave_em_outra_caixa_e_ignorada()
    {
        var resultado = EsquemaDoDesenho.Ler(Json("""
            {"versaoEsquema":1,"pagina":{"largura":2480,"altura":3508},"Bolha":{"raio":100000},
             "elementos":[{"id":"g","tipo":"GradeDeQuestoes","x":500,"y":1400,"colunas":1,"questoesPorColuna":4,
               "primeiraQuestao":1,"alternativas":4,"passoAlternativa":90,"passoQuestao":90,"passoColuna":0,
               "Quantidade":2000000000,"Alternativas":2000000000,"QuestoesPorColuna":0}],
             "Elementos":[null]}
            """));

        Assert.Empty(resultado.Erros);
        Assert.Equal(BolhaDoDesenho.RaioPadrao, resultado.Documento!.Bolha.Raio);
        var grade = Assert.IsType<ElementoGradeDeQuestoes>(Assert.Single(resultado.Documento.Elementos));
        Assert.Equal((4, 4, (int?)null), (grade.QuestoesPorColuna, grade.Alternativas, grade.Quantidade));
    }

    [Theory]
    [InlineData("""{"id":"q","tipo":"Qr","x":1,"x":2,"y":1,"largura":540,"altura":540}""")]
    [InlineData("""{"id":"q","tipo":"Qr","tipo":"Qr","x":1,"y":1,"largura":540,"altura":540}""")]
    [InlineData("""{"$id":"1","id":"q","tipo":"Qr","x":1,"y":1,"largura":540,"altura":540}""")]
    [InlineData("""{"$ref":"1","id":"q","tipo":"Qr","x":1,"y":1,"largura":540,"altura":540}""")]
    [InlineData("""{"id":"t","tipo":"Texto","x":1,"y":1,"largura":90,"altura":90,"tamanhoFonte":10,"texto":"a\ud800"}""")]
    public void O_que_so_o_leitor_de_json_ve_vira_erro_do_documento(string elemento)
    {
        var resultado = EsquemaDoDesenho.Ler(Json(
            $$"""{"versaoEsquema":1,"pagina":{"largura":2480,"altura":3508},"elementos":[{{elemento}}]}"""));

        Assert.Null(resultado.Documento);
        Assert.Equal(["documento"], resultado.Erros.Keys);
    }

    [Theory]
    [InlineData("\\u0000", false)]
    [InlineData("\\u0007", false)]
    [InlineData("\\n\\r\\t", true)]
    public void Controles_no_texto_so_quebra_de_linha_e_tabulacao(string escape, bool aceito)
    {
        var resultado = EsquemaDoDesenho.Ler(Json(
            """{"versaoEsquema":1,"pagina":{"largura":2480,"altura":3508},"elementos":[{"id":"t","tipo":"Texto","""
            + $$""" "x":1,"y":1,"largura":900,"altura":90,"tamanhoFonte":10,"texto":"a{{escape}}b"}]}"""));

        string[] esperado = aceito ? [] : ["documento.elementos[0].texto"];
        Assert.Equal(esperado, resultado.Erros.Keys);
    }

    private const string IdDaImagem = "7b1c9c0e-0000-4000-8000-000000000001";

    private static string Documento2(string pagina = "", string elementos = "")
        => $$"""
            { "versaoEsquema": 2, "pagina": { "largura": 2480, "altura": 3508 {{pagina}} }, "elementos": [ {{elementos}} ] }
            """;

    private static string Texto2(string extra = "")
        => $$"""{ "id": "t", "tipo": "Texto", "x": 1, "y": 1, "largura": 500, "altura": 100, "texto": "a", "tamanhoFonte": 10 {{extra}} }""";

    private static DocumentoDesenho Lido(string json)
    {
        var resultado = EsquemaDoDesenho.Ler(Json(json));
        Assert.Empty(resultado.Erros);
        return resultado.Documento!;
    }

    private static void Erro2(string json, string caminho)
    {
        var resultado = EsquemaDoDesenho.Ler(Json(json));
        Assert.Null(resultado.Documento);
        Assert.Contains(caminho, resultado.Erros.Keys);
    }

    [Fact]
    public void Ler_DocumentoNaVersao1_DevePromoverParaA2ComOsPadroes()
    {
        var documento = Lido(Exemplo);

        Assert.Equal(2, documento.VersaoEsquema);
        Assert.Null(documento.Pagina.Fundo);
        Assert.Null(documento.Pagina.MarcaDagua);
        var texto = Assert.IsType<ElementoTexto>(Lido(
            """{ "versaoEsquema": 1, "pagina": { "largura": 2480, "altura": 3508 }, "elementos": [ """ + Texto2() + "] }")
            .Elementos[0]);
        Assert.Equal(("DejaVu Sans", false, false, "#000000"), (texto.Familia, texto.Italico, texto.Sublinhado, texto.Cor));
        Assert.Contains("\"versaoEsquema\":2", EsquemaDoDesenho.Serializar(documento));
    }

    [Fact]
    public void Ler_CamposDaVersao2NumDocumento1_DeveHonraLos()
    {
        var documento = Lido("""{ "versaoEsquema": 1, "pagina": { "largura": 2480, "altura": 3508 }, "elementos": [ """
            + Texto2(""", "familia": "Liberation Mono", "italico": true, "sublinhado": true, "cor": "#AABBCC" """) + "] }");

        var texto = Assert.IsType<ElementoTexto>(documento.Elementos[0]);
        Assert.Equal(("Liberation Mono", true, true, "#aabbcc"), (texto.Familia, texto.Italico, texto.Sublinhado, texto.Cor));
    }

    [Fact]
    public void Desserializar_JsonGravadoNaVersao1_DevePromover()
    {
        var documento = EsquemaDoDesenho.Desserializar(
            """{ "versaoEsquema": 1, "pagina": { "largura": 2480, "altura": 3508 }, "elementos": [ """ + Texto2() + "] }");

        Assert.Equal(2, documento.VersaoEsquema);
        Assert.Equal("DejaVu Sans", Assert.IsType<ElementoTexto>(documento.Elementos[0]).Familia);
    }

    [Theory]
    [InlineData("""{ "tipo": "cor", "cor": "#FFF8E0", "opacidade": 0.4, "imagemId": "7b1c9c0e-0000-4000-8000-000000000001" }""",
        TipoDeFundo.Cor, "#fff8e0", null, null)]
    [InlineData("""{ "tipo": "imagem", "imagemId": "7b1c9c0e-0000-4000-8000-000000000001", "cor": "#000000" }""",
        TipoDeFundo.Imagem, null, IdDaImagem, 0.3)]
    [InlineData("""{ "tipo": "imagem", "imagemId": "7b1c9c0e-0000-4000-8000-000000000001", "opacidade": 0 }""",
        TipoDeFundo.Imagem, null, IdDaImagem, 0.0)]
    [InlineData("""{ "tipo": "cor", "cor": "#ffffff", "imagemId": "", "opacidade": "x" }""",
        TipoDeFundo.Cor, "#ffffff", null, null)]
    [InlineData("""{ "tipo": "imagem", "imagemId": "7b1c9c0e-0000-4000-8000-000000000001", "cor": 3 }""",
        TipoDeFundo.Imagem, null, IdDaImagem, 0.3)]
    public void Ler_Fundo_DeveNormalizarSoOsCamposDoTipo(
        string fundo, TipoDeFundo tipo, string? cor, string? imagemId, double? opacidade)
    {
        var lido = Lido(Documento2(""", "fundo": """ + fundo)).Pagina.Fundo!;

        Assert.Equal(new FundoDaPagina(tipo, cor, imagemId is null ? null : Guid.Parse(imagemId), opacidade), lido);
    }

    [Theory]
    [InlineData("""{ "tipo": "nenhum", "cor": "#000000" }""")]
    [InlineData("""{ "tipo": "nenhum", "imagemId": "", "opacidade": null }""")]
    [InlineData("null")]
    public void Ler_SemFundo_NaoGravaFundo(string fundo)
    {
        var documento = Lido(Documento2(""", "fundo": """ + fundo));

        Assert.Null(documento.Pagina.Fundo);
        Assert.DoesNotContain("fundo", EsquemaDoDesenho.Serializar(documento));
    }

    [Theory]
    [InlineData("{}", "documento.pagina.fundo.tipo")]
    [InlineData("""{ "tipo": "gradiente" }""", "documento.pagina.fundo.tipo")]
    [InlineData("""{ "tipo": "cor" }""", "documento.pagina.fundo.cor")]
    [InlineData("""{ "tipo": "cor", "cor": "#fff" }""", "documento.pagina.fundo.cor")]
    [InlineData("""{ "tipo": "cor", "cor": "#ffffff\n" }""", "documento.pagina.fundo.cor")]
    [InlineData("""{ "tipo": "imagem" }""", "documento.pagina.fundo.imagemId")]
    [InlineData("""{ "tipo": "imagem", "imagemId": "abc" }""", "documento.pagina.fundo.imagemId")]
    [InlineData("""{ "tipo": "imagem", "imagemId": "7b1c9c0e-0000-4000-8000-000000000001", "opacidade": 0.51 }""",
        "documento.pagina.fundo.opacidade")]
    [InlineData("""{ "tipo": "imagem", "imagemId": "7b1c9c0e-0000-4000-8000-000000000001", "opacidade": 0.125 }""",
        "documento.pagina.fundo.opacidade")]
    [InlineData("""{ "tipo": "imagem", "imagemId": "7b1c9c0e-0000-4000-8000-000000000001", "opacidade": "0.2" }""",
        "documento.pagina.fundo.opacidade")]
    [InlineData("3", "documento.pagina.fundo")]
    public void Ler_FundoForaDoEsquema_DeveRecusarPeloCaminho(string fundo, string caminho)
        => Erro2(Documento2(""", "fundo": """ + fundo), caminho);

    [Fact]
    public void Ler_MarcaDagua_DeveAplicarOsPadroes()
    {
        var documento = Lido(Documento2($$""", "marcaDagua": { "imagemId": "{{IdDaImagem}}" }"""));

        Assert.Equal(new MarcaDagua(Guid.Parse(IdDaImagem), 0.15, 50, 0, null), documento.Pagina.MarcaDagua);
    }

    [Theory]
    [InlineData("{}", "imagemId")]
    [InlineData("\"opacidade\": 0.04", "opacidade")]
    [InlineData("\"opacidade\": 0.6", "opacidade")]
    [InlineData("\"escala\": 9", "escala")]
    [InlineData("\"escala\": 101", "escala")]
    [InlineData("\"escala\": 50.5", "escala")]
    [InlineData("\"rotacao\": -91", "rotacao")]
    [InlineData("\"rotacao\": 91", "rotacao")]
    [InlineData("\"centro\": { \"x\": 2481, \"y\": 0 }", "centro.x")]
    [InlineData("\"centro\": { \"x\": 0 }", "centro.y")]
    [InlineData("\"centro\": 1", "centro")]
    public void Ler_MarcaDaguaForaDoEsquema_DeveRecusarPeloCaminho(string campo, string caminho)
    {
        var corpo = campo == "{}" ? campo : $$"""{ "imagemId": "{{IdDaImagem}}", {{campo}} }""";

        Erro2(Documento2(""", "marcaDagua": """ + corpo), $"documento.pagina.marcaDagua.{caminho}");
    }

    [Theory]
    [InlineData("\"familia\": \"Arial\"", "familia")]
    [InlineData("\"familia\": null", "familia")]
    [InlineData("\"italico\": 1", "italico")]
    [InlineData("\"sublinhado\": \"sim\"", "sublinhado")]
    [InlineData("\"cor\": \"#12345\"", "cor")]
    [InlineData("\"cor\": \"vermelho\"", "cor")]
    public void Ler_EstiloDeTextoForaDoEsquema_DeveRecusarPeloCaminho(string extra, string campo)
    {
        Erro2(Documento2(elementos: Texto2(", " + extra)), $"documento.elementos[0].{campo}");
        Erro2(
            Documento2(elementos: Texto2(", " + extra).Replace("\"Texto\"", "\"CaixaDeTexto\", \"espessura\": 1")),
            $"documento.elementos[0].{campo}");
    }

    private static string Imagem(string extra = "", string id = IdDaImagem)
        => $$"""{ "id": "img1", "tipo": "Imagem", "x": 200, "y": 120, "largura": 400, "altura": 200, "imagemId": "{{id}}" {{extra}} }""";

    [Fact]
    public void Ler_Imagem_DeveAplicarOsPadroesEVoltarIgual()
    {
        var documento = Lido(Documento2(elementos: Imagem()));

        Assert.Equal(
            new ElementoImagem("img1", 200, 120, 400, 200, Guid.Parse(IdDaImagem), 1, true), documento.Elementos[0]);
        var json = EsquemaDoDesenho.Serializar(documento);
        Assert.Contains("\"tipo\":\"Imagem\"", json);
        Assert.Equal(documento.Elementos[0], EsquemaDoDesenho.Desserializar(json).Elementos[0]);
    }

    [Theory]
    [InlineData("\"opacidade\": 0.04", "opacidade")]
    [InlineData("\"opacidade\": 1.01", "opacidade")]
    [InlineData("\"manterProporcao\": 0", "manterProporcao")]
    [InlineData("\"largura\": 0", "largura")]
    public void Ler_ImagemForaDoEsquema_DeveRecusarPeloCaminho(string extra, string campo)
    {
        // A chave repetida é barrada pelo leitor de JSON; troque o valor em vez de acrescentar.
        var json = JsonNode.Parse(Imagem())!.AsObject();
        var novo = JsonNode.Parse("{" + extra + "}")!.AsObject();
        foreach (var (chave, valor) in novo)
        {
            json[chave] = valor!.DeepClone();
        }

        Erro2(Documento2(elementos: json.ToJsonString()), $"documento.elementos[0].{campo}");
    }

    [Fact]
    public void Ler_ImagemSemImagemId_DeveRecusar()
        => Erro2(
            Documento2(elementos: """{ "id": "i", "tipo": "Imagem", "x": 1, "y": 1, "largura": 1, "altura": 1 }"""),
            "documento.elementos[0].imagemId");

    [Fact]
    public void ImagensReferenciadas_DeveReunirFundoMarcaEComponentesSemRepetir()
    {
        var outra = "7b1c9c0e-0000-4000-8000-000000000002";
        var documento = Lido(Documento2(
            $$""", "fundo": { "tipo": "imagem", "imagemId": "{{IdDaImagem}}" }, "marcaDagua": { "imagemId": "{{outra}}" }""",
            Imagem() + "," + Imagem(id: outra).Replace("img1", "img2")));

        Assert.Equal([Guid.Parse(IdDaImagem), Guid.Parse(outra)], documento.ImagensReferenciadas());
        Assert.True(documento.ExigeConferenciaBloqueante());
        Assert.True(documento.UsaCor());
    }

    [Theory]
    [InlineData("#000000", false)]
    [InlineData("#808080", false)]
    [InlineData("#800000", true)]
    public void UsaCor_TextoColorido_DeveValerSoForaDoCinza(string cor, bool esperado)
    {
        var documento = Lido(Documento2(elementos: Texto2($$""", "cor": "{{cor}}" """)));

        Assert.Equal(esperado, documento.UsaCor());
        Assert.False(documento.ExigeConferenciaBloqueante());
    }

    [Fact]
    public void ExigeConferenciaBloqueante_SemFundoMarcaNemImagem_DeveSerFalso()
    {
        var documento = DesenhosDeTeste.Padrao();

        Assert.False(documento.ExigeConferenciaBloqueante());
        Assert.False(documento.UsaCor());
        Assert.True((documento with { Pagina = documento.Pagina with { Fundo = new(TipoDeFundo.Cor, "#ffffff") } }).UsaCor());
    }

    [Theory]
    [InlineData("#ffffff", 1.0)]
    [InlineData("#000000", 0.0)]
    [InlineData("#ff0000", 0.2126)]
    public void Luminancia_DeveSeguirAWcag(string cor, double esperada)
        => Assert.Equal(esperada, CorDoDesenho.Luminancia(cor), 4);
}
