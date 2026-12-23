namespace SistemaCorrecao.Testes.Integracao.Templates;

public sealed class CadastroDeTemplatesTestes(ApiFixture api) : TesteDeDesenho(api)
{
    [Fact]
    public async Task Cria_lista_detalha_e_altera_um_template()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);

        using (var resposta = await http.Enviar("POST", "/templates", Cadastro(32, "  Cartão do 9º ano  ")))
        {
            Assert.Equal(201, (int)resposta.StatusCode);
            Assert.NotNull(resposta.Headers.Location);
        }

        var qse = await http.Enviar("POST", "/templates", Cadastro(37, "Questionário", 70, 9, "Qse")).Json(201);
        Assert.Equal("Rascunho", qse.Texto("situacao"));

        var lista = await http.Enviar("GET", "/templates").Json(200);
        Assert.Equal(2, lista.Em("total").GetInt32());
        Assert.Equal([32, 37], lista.Em("itens").EnumerateArray().Select(i => i.Em("codigoQr").GetInt32()));
        var id = lista.Em("itens")[0].Texto("id");
        Assert.Equal("Cartão do 9º ano", lista.Em("itens")[0].Texto("nome"));
        Assert.Equal(JsonValueKind.Null, lista.Em("itens")[0].Em("versaoLayoutPublicada").ValueKind);

        foreach (var (consulta, esperado) in new[]
        {
            ("tipo=Qse", 37), ("busca=cartao", 32), ("busca=37", 37), ("qtdAlternativas=4", 32),
            ("qtdQuestoes=70", 37), ("situacao=Rascunho&ordenar=-codigoQr&tamanho=1", 37), ("ordenar=nome&tamanho=1", 32),
        })
        {
            var filtrada = await http.Enviar("GET", $"/templates?{consulta}").Json(200);
            Assert.Equal(esperado, filtrada.Em("itens")[0].Em("codigoQr").GetInt32());
        }

        var detalhe = await M.Restrito.Http.Enviar("GET", "/templates").Json(200);
        Assert.Equal(2, detalhe.Em("total").GetInt32());

        var template = await http.Enviar("GET", $"/templates/{id}").Json(200);
        Assert.False(template.Em("emUso").GetBoolean());
        Assert.False(template.Em("temMaster").GetBoolean());
        Assert.Equal(0, template.Em("calibracaoVersao").GetInt32());
        Assert.Equal(JsonValueKind.Null, template.Em("layoutPublicado").ValueKind);
        Assert.Equal(
            ["Qr", "Nome", "Matricula", "Turma", "Unidade"],
            template.Em("posicoes").EnumerateArray().Select(p => p.Texto("campo")));

        var alterado = await http.Enviar("PUT", $"/templates/{id}", Cadastro(33, "Cartão 33", 44, 5)).Json(200);
        Assert.Equal(33, alterado.Em("codigoQr").GetInt32());
        Assert.Equal(44, alterado.Em("qtdQuestoes").GetInt32());

        await http.Enviar("PUT", $"/templates/{id}", Cadastro(37, "Outro")).Json(409);
        await http.Enviar("POST", "/templates", Cadastro(33, "Repetido")).Json(409);
    }

    [Fact]
    public async Task Template_em_uso_so_aceita_trocar_o_nome()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Imagens.Png(1000, 1414))).Json(200);
        Avaliacoes.TemplateEmUso = true;

        await http.Enviar("PUT", $"/templates/{id}", Cadastro(32, "Novo nome")).Json(200);
        await http.Enviar("PUT", $"/templates/{id}", Cadastro(32, "Novo nome", 44)).Json(409);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Imagens.Png(1000, 1414))).Json(409);
        Assert.True((await http.Enviar("GET", $"/templates/{id}").Json(200)).Em("emUso").GetBoolean());
    }

    /// <summary>Os 18 endpoints: pedido inválido, recurso de outro cliente e perfil insuficiente.</summary>
    [Fact]
    public async Task Cada_endpoint_recusa_pedido_invalido_outro_cliente_e_perfil_insuficiente()
    {
        await using var fabrica = Fabrica();
        var doB = await CriarComLayoutAsync(fabrica.Como(M.B.Admin.Http));
        var admin = fabrica.Como(M.A1.Admin.Http);
        var leitor = fabrica.Como(M.A1.Leitor.Http);
        var operador = fabrica.Como(M.Multi.Http);
        var meu = await CriarAsync(admin, 40, "Meu template");

        (string Metodo, string Rota, Func<object?> Corpo)[] porId =
        [
            ("GET", "", () => null),
            ("PUT", "", () => Cadastro()),
            ("PUT", "/master", () => Png(Imagens.Png(1000, 1414))),
            ("GET", "/master", () => null),
            ("POST", "/layouts", () => new { motivo = "Extrair de novo" }),
            ("GET", "/layouts", () => null),
            ("GET", "/layouts/1", () => null),
            ("GET", "/layouts/1/previa", () => null),
            ("POST", "/layouts/1/publicar", () => null),
            ("POST", "/layouts/1/arquivar", () => null),
            ("GET", "/calibracao", () => null),
            ("PUT", "/calibracao", () => new { limiarMarcada = 0.7m }),
            ("PUT", "/posicoes", () => new { posicoes = Array.Empty<object>() }),
            ("POST", "/ativar", () => null),
            ("POST", "/arquivar", () => null),
        ];

        foreach (var (metodo, rota, corpo) in porId)
        {
            await admin.Enviar(metodo, $"/templates/nao-e-um-id{rota}", corpo()).Json(400);
            await admin.Enviar(metodo, $"/templates/{doB}{rota}", corpo()).Json(404);
            await leitor.Enviar(metodo, $"/templates/{meu}{rota}", corpo()).Json(403);
            if (metodo != "GET")
            {
                await operador.Enviar(metodo, $"/templates/{meu}{rota}", corpo()).Json(403);
            }
        }

        // Listagem, criação e carga inicial não recebem id alheio.
        await admin.Enviar("GET", "/templates?ordenar=tipo").Json(400);
        await admin.Enviar("POST", "/templates", new { tipo = "Prova", nome = "x" }).Json(400);
        await admin.Enviar("POST", "/templates/carga-inicial", new { conjunto = "nao-existe" }).Json(403);
        await leitor.Enviar("GET", "/templates").Json(403);
        await leitor.Enviar("POST", "/templates", Cadastro(50)).Json(403);
        await operador.Enviar("POST", "/templates", Cadastro(50)).Json(403);
        await leitor.Enviar("POST", "/templates/carga-inicial", new { }).Json(403);
        await operador.Enviar("POST", "/templates/carga-inicial", new { conjunto = "sjm" }).Json(403);
        await operador.Enviar("GET", "/templates").Json(200);
        var lista = await admin.Enviar("GET", "/templates?tamanho=100").Json(200);
        Assert.Equal([meu], lista.Ids());
        await CriarAsync(admin, 32, "Mesmo código do outro cliente");

        // Nada do que foi tentado mudou o template alheio.
        var intacto = await fabrica.Como(M.B.Admin.Http).Enviar("GET", $"/templates/{doB}").Json(200);
        Assert.Equal("Rascunho", intacto.Texto("situacao"));
        Assert.Equal(0, intacto.Em("calibracaoVersao").GetInt32());
    }

    [Fact]
    public async Task Sem_cliente_ativo_nao_ha_templates()
        => await M.Geral.Enviar("GET", "/templates").Json(403);

    [Fact]
    public async Task Template_desenhado_nasce_sem_letras_de_codigo_e_valida_os_campos_do_cartao()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);

        var criado = await http.Enviar("POST", "/templates", CadastroDesenhado()).Json(201);

        Assert.Equal(("Desenho", false), (criado.Texto("origemMaster"), criado.Em("temDesenho").GetBoolean()));
        Assert.Equal(0, criado.Em("qtdCodigoDeficiencia").GetInt32());
        Assert.Equal(JsonValueKind.Null, criado.Em("qtdFlags").ValueKind);
        var naLista = (await http.Enviar("GET", "/templates").Json(200)).Em("itens")[0];
        Assert.Equal(("Desenho", 0), (naLista.Texto("origemMaster"), naLista.Em("qtdCodigoDeficiencia").GetInt32()));

        object Pedido(
            string tipo = "Prova", string? origemMaster = "Desenho", int? qtdFlags = null, int? qtdCodigoDeficiencia = null)
            => new
            {
                tipo, codigoQr = 41, nome = "Inválido", qtdQuestoes = 20, qtdAlternativas = 4, origemMaster, qtdFlags,
                qtdCodigoDeficiencia,
            };

        foreach (var (pedido, campo) in new (object, string)[]
        {
            (Pedido(origemMaster: "Outra"), "origemMaster"),
            (Pedido(tipo: "Qse"), "origemMaster"),
            (Pedido(qtdFlags: 9), "qtdFlags"),
            (Pedido(qtdCodigoDeficiencia: 7), "qtdCodigoDeficiencia"),
        })
        {
            var erro = await http.Enviar("POST", "/templates", pedido).Json(400);
            Assert.True(erro.Em("errors").TryGetProperty(campo, out _), erro.GetRawText());
        }
    }

    [Fact]
    public async Task Troca_de_origem_mantem_master_layout_e_desenho_e_publicado_congela_as_quantidades()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);

        object Cartao(string? origemMaster, string nome = "Cartão 32", int? qtdFlags = null) => new
        {
            tipo = "Prova", codigoQr = 32, nome, qtdQuestoes = 32, qtdAlternativas = 4, origemMaster, qtdFlags,
        };

        Avaliacoes.TemplateEmUso = true;
        await http.Enviar("PUT", $"/templates/{id}", Cartao("Desenho")).Json(409);
        Avaliacoes.TemplateEmUso = false;

        var desenhado = await http.Enviar("PUT", $"/templates/{id}", Cartao("Desenho")).Json(200);
        Assert.Equal(("Desenho", true), (desenhado.Texto("origemMaster"), desenhado.Em("temMaster").GetBoolean()));
        Assert.Equal(1, desenhado.Em("layoutPublicado.versao").GetInt32());

        // Publicado: a quantidade não muda; omitida, fica a gravada.
        await http.Enviar("PUT", $"/templates/{id}", Cartao(null, qtdFlags: 1)).Json(409);
        var renomeado = await http.Enviar("PUT", $"/templates/{id}", Cartao(null, "Renomeado")).Json(200);
        Assert.Equal(("Renomeado", "Desenho"), (renomeado.Texto("nome"), renomeado.Texto("origemMaster")));

        await SalvarAsync(http, id, 0, Desenhos.Padrao());
        var deArquivo = await http.Enviar("PUT", $"/templates/{id}", Cartao("Arquivo", "Renomeado")).Json(200);
        Assert.Equal(("Arquivo", true), (deArquivo.Texto("origemMaster"), deArquivo.Em("temMaster").GetBoolean()));
        Assert.True(deArquivo.Em("temDesenho").GetBoolean());
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);
    }
}
