namespace SistemaCorrecao.Testes.Integracao;

public sealed class TenancyTestes(ApiFixture api) : TesteDeApi(api)
{
    private static string[] CamposComErro(JsonElement problema)
        => [.. problema.GetProperty("errors").EnumerateObject().Select(p => p.Name).Order()];

    [Fact]
    public async Task Empresa_nao_e_criada_se_o_administrador_falhar()
    {
        var slug = $"atomica-{M.Sufixo}";

        var conflito = await M.Geral.Enviar("POST", "/empresas", new
        {
            nome = $"Atômica {M.Sufixo}",
            slug,
            administrador = new { nome = "Repetido", email = M.X.Admin.Email },
        }).Json(409);

        Assert.Equal("duplicado", conflito.Texto("codigo"));
        var lista = await M.Geral.Enviar("GET", $"/empresas?busca={slug}").Json(200);
        Assert.Equal(0, lista.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Erros_de_validacao_usam_camelCase_com_ponto()
    {
        var problema = await M.Geral.Enviar("POST", "/empresas", new
        {
            nome = "x",
            slug = "Slug Ruim",
            tema = new { corPrimaria = "#FFFF00" },
            administrador = new { nome = "Fulano", email = "nao-e-email" },
        }).Json(400);

        Assert.Equal("validacao", problema.Texto("codigo"));
        Assert.Equal("urn:sc:problema:validacao", problema.Texto("type"));
        Assert.Equal(["administrador.email", "nome", "slug", "tema.corPrimaria"], CamposComErro(problema));
    }

    [Theory]
    [InlineData("nome")]
    [InlineData("slug")]
    [InlineData("dominio")]
    public async Task Empresa_duplicada_responde_409(string campo)
    {
        await M.Geral.Enviar("POST", "/empresas", new
        {
            nome = campo == "nome" ? M.X.Nome.ToUpperInvariant() : $"Nova {M.Sufixo}",
            slug = campo == "slug" ? M.X.Slug : $"nova-{M.Sufixo}",
            // O domínio é único entre empresas e clientes.
            dominio = campo == "dominio" ? M.B.Dominio : null,
            administrador = new { nome = "Novo", email = $"novo-{M.Sufixo}@n.test" },
        }).Json(409);
    }

    [Fact]
    public async Task Nome_e_inep_de_unidade_sao_unicos_so_dentro_do_cliente()
    {
        var unidade = new { nome = "Escola Repetida", codigoInep = "33333333" };

        await M.A1.Admin.Http.Enviar("POST", "/unidades", unidade).Json(201);
        await M.B.Admin.Http.Enviar("POST", "/unidades", unidade).Json(201);
        await M.A1.Admin.Http.Enviar("POST", "/unidades", new { nome = "ESCOLA REPETIDA" }).Json(409);
        await M.A1.Admin.Http.Enviar("POST", "/unidades", new { nome = "Outra", codigoInep = "33333333" }).Json(409);
    }

    [Fact]
    public async Task Slug_e_empresa_sao_imutaveis()
    {
        var empresa = await M.X.Admin.Http.Enviar("PUT", $"/empresas/{M.X.Id}", new { nome = M.X.Nome, slug = "outro" }).Json(400);
        Assert.Equal(["slug"], CamposComErro(empresa));

        var cliente = await M.X.Admin.Http
            .Enviar("PUT", $"/clientes/{M.A1.Id}", new { nome = M.A1.Nome, empresaId = M.Y.Id }).Json(400);
        Assert.Equal(["empresaId"], CamposComErro(cliente));
    }

    [Fact]
    public async Task So_o_AdminGeral_ativa_ou_desativa_empresa()
    {
        await M.X.Admin.Http.Enviar("PUT", $"/empresas/{M.X.Id}", new { nome = M.X.Nome, ativo = false }).Json(403);

        var mantida = await M.X.Admin.Http.Enviar("PUT", $"/empresas/{M.X.Id}", new { nome = M.X.Nome }).Json(200);
        Assert.True(mantida.GetProperty("ativo").GetBoolean());
        // PUT é a representação completa: o domínio omitido sai.
        Assert.Equal(JsonValueKind.Null, mantida.GetProperty("dominio").ValueKind);
        Assert.Equal(2, mantida.GetProperty("quantidadeClientes").GetInt32());
    }

    [Fact]
    public async Task Desativar_e_idempotente_e_o_PUT_reativa()
    {
        var rota = $"/unidades/{M.A1.Unidade2}";

        await M.A1.Admin.Http.Enviar("DELETE", rota).Json(204);
        await M.A1.Admin.Http.Enviar("DELETE", rota).Json(204);
        Assert.False((await M.A1.Admin.Http.Enviar("GET", rota).Json(200)).GetProperty("ativo").GetBoolean());

        var reativada = await M.A1.Admin.Http.Enviar("PUT", rota, new { nome = "Escola a12", ativo = true }).Json(200);
        Assert.True(reativada.GetProperty("ativo").GetBoolean());
        Assert.EndsWith("Z", reativada.Texto("atualizadoEm"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tamanho=101")]
    [InlineData("tamanho=0")]
    [InlineData("pagina=0")]
    [InlineData("pagina=abc")]
    [InlineData("ordenar=senha")]
    public async Task Parametros_de_listagem_invalidos_respondem_400(string consulta)
    {
        foreach (var rota in new[] { "/empresas", "/clientes", "/unidades", "/usuarios" })
        {
            var http = rota == "/unidades" ? M.A1.Admin.Http : M.Geral;
            await http.Enviar("GET", $"{rota}?{consulta}").Json(400);
        }
    }

    [Fact]
    public async Task Listagem_pagina_ordena_filtra_e_busca_sem_acento()
    {
        await M.A1.Admin.Http.Enviar("POST", "/unidades", new { nome = "Escola São João", distrito = "Zona Leste" }).Json(201);

        var achada = await M.A1.Admin.Http.Enviar("GET", "/unidades?busca=sao%20joao").Json(200);
        Assert.Equal(1, achada.GetProperty("total").GetInt32());

        var segunda = await M.A1.Admin.Http.Enviar("GET", "/unidades?tamanho=2&pagina=2&ordenar=-nome").Json(200);
        Assert.Equal(3, segunda.GetProperty("total").GetInt32());
        Assert.Single(segunda.GetProperty("itens").EnumerateArray());

        var alem = await M.A1.Admin.Http.Enviar("GET", "/unidades?pagina=99").Json(200);
        Assert.Empty(alem.GetProperty("itens").EnumerateArray());

        var porDistrito = await M.A1.Admin.Http.Enviar("GET", "/unidades?distrito=Zona%20Leste").Json(200);
        Assert.Equal(1, porDistrito.GetProperty("total").GetInt32());

        var distritos = await M.A1.Admin.Http.Enviar("GET", "/unidades/distritos").Json(200);
        Assert.Equal([M.A1.Distrito, "Zona Leste"], distritos.EnumerateArray().Select(d => d.GetString()));
    }

    [Fact]
    public async Task Identidade_publica_resolve_pelo_dominio_com_tema_efetivo()
    {
        await M.X.Admin.Http.Enviar("PUT", $"/empresas/{M.X.Id}", new
        {
            nome = M.X.Nome,
            dominio = M.X.Dominio,
            tema = new { corPrimaria = "#14532d", corSecundaria = "#FACC15" },
        }).Json(200);
        await M.X.Admin.Http.Enviar("PUT", $"/clientes/{M.A1.Id}", new
        {
            nome = M.A1.Nome,
            dominio = M.A1.Dominio,
            tema = new { corSecundaria = "#E8731A" },
        }).Json(200);
        var anonimo = Api.Anonimo();

        var cliente = await anonimo.Enviar("GET", $"/publico/identidade?dominio={M.A1.Dominio.ToUpperInvariant()}").Json(200);
        Assert.Equal(M.A1.Id, cliente.Texto("cliente.id"));
        Assert.Equal("#14532D", cliente.Texto("tema.corPrimaria"));
        Assert.Equal("#E8731A", cliente.Texto("tema.corSecundaria"));

        var empresa = await anonimo.Enviar("GET", $"/publico/identidade?dominio={M.X.Dominio}").Json(200);
        Assert.Equal(JsonValueKind.Null, empresa.GetProperty("cliente").ValueKind);
        Assert.Equal("#FACC15", empresa.Texto("tema.corSecundaria"));

        var desconhecido = await anonimo.Enviar("GET", "/publico/identidade?dominio=nao-existe.test").Json(404);
        Assert.Equal("dominio-desconhecido", desconhecido.Texto("codigo"));
        await anonimo.Enviar("GET", "/publico/identidade").Json(400);
    }

    [Fact]
    public async Task Perfis_vao_ate_o_do_chamador()
    {
        static IEnumerable<string> Codigos(JsonElement lista) => lista.EnumerateArray().Select(p => p.Texto("codigo"));

        var geral = await M.Geral.Enviar("GET", "/perfis").Json(200);
        var gestor = await M.A1.Admin.Http.Enviar("GET", "/perfis").Json(200);

        Assert.Equal(["AdminGeral", "AdminEmpresa", "AdminCliente", "Operador", "Leitor"], Codigos(geral));
        Assert.Equal(["AdminCliente", "Operador", "Leitor"], Codigos(gestor));
    }

    [Fact]
    public async Task Ninguem_concede_perfil_acima_do_seu_nem_altera_o_proprio_acesso()
    {
        var acima = await M.A1.Admin.Http.Enviar("POST", "/usuarios", new
        {
            nome = "Superior", email = $"sup-{M.Sufixo}@rede.test", perfil = "AdminEmpresa",
        }).Json(400);
        Assert.Equal(["perfil"], CamposComErro(acima));

        var eu = M.A1.Admin;
        await eu.Http.Enviar("PUT", $"/usuarios/{eu.Id}", new { nome = "Eu mesmo", email = eu.Email, perfil = "Leitor" }).Json(403);
        await eu.Http.Enviar("DELETE", $"/usuarios/{eu.Id}").Json(403);
        await eu.Http.Enviar("POST", $"/usuarios/{eu.Id}/redefinir-senha").Json(403);
        await eu.Http.Enviar("DELETE", $"/usuarios/{eu.Id}/vinculos/{M.A1.Id}").Json(403);
    }

    [Fact]
    public async Task Vinculos_sao_upsert_e_a_remocao_revoga_a_sessao()
    {
        var rota = $"/usuarios/{M.A1.Leitor.Id}/vinculos/{M.A2.Id}";

        await M.X.Admin.Http.Enviar("PUT", rota).Json(201);
        var atualizado = await M.X.Admin.Http.Enviar("PUT", rota, new { unidadeId = M.A2.Unidade1 }).Json(200);
        Assert.Equal(M.A2.Unidade1, atualizado.Texto("unidadeId"));

        var outraUnidade = await M.X.Admin.Http.Enviar("PUT", rota, new { unidadeId = M.A1.Unidade1 }).Json(400);
        Assert.Equal(["unidadeId"], CamposComErro(outraUnidade));

        await M.X.Admin.Http.Enviar("DELETE", $"/usuarios/{M.A1.Leitor.Id}/vinculos/{M.A1.Id}").Json(204);
        await M.X.Admin.Http.Enviar("DELETE", $"/usuarios/{M.A1.Leitor.Id}/vinculos/{M.A1.Id}").Json(204);
        await M.A1.Leitor.Http.Enviar("GET", "/unidades").Json(401);
    }

    [Fact]
    public async Task Promover_a_AdminEmpresa_apaga_os_vinculos()
    {
        var promovido = await M.X.Admin.Http.Enviar("PUT", $"/usuarios/{M.Multi.Id}", new
        {
            nome = "Promovido", email = M.Multi.Email, perfil = "AdminEmpresa",
        }).Json(200);

        Assert.Empty(promovido.GetProperty("vinculos").EnumerateArray());
        await M.Multi.Http.Enviar("GET", "/auth/me").Json(401);
    }

    [Fact]
    public async Task Lista_de_usuarios_filtra_por_perfil_cliente_e_busca()
    {
        var doCliente = await M.X.Admin.Http.Enviar("GET", $"/usuarios?clienteId={M.A2.Id}&ordenar=-ultimoAcessoEm").Json(200);
        Assert.Equal(3, doCliente.GetProperty("total").GetInt32());

        var leitores = await M.X.Admin.Http.Enviar("GET", $"/usuarios?perfil=Leitor&busca={M.Sufixo}").Json(200);
        Assert.Equal(2, leitores.GetProperty("total").GetInt32());
        Assert.Equal(1, leitores.GetProperty("itens")[0].GetProperty("quantidadeVinculos").GetInt32());

        await M.X.Admin.Http.Enviar("GET", "/usuarios?perfil=Chefe").Json(400);
    }

    [Fact]
    public async Task Listas_trazem_o_que_e_do_chamador()
    {
        var clientes = await M.X.Admin.Http.Enviar("GET", "/clientes").Json(200);
        Assert.Equal([M.A1.Id, M.A2.Id], clientes.Ids());

        var vinculos = await M.X.Admin.Http.Enviar("GET", $"/usuarios/{M.Multi.Id}/vinculos").Json(200);
        Assert.Equal([M.A1.Id, M.A2.Id], vinculos.EnumerateArray().Select(v => v.Texto("clienteId")));
    }

    [Fact]
    public async Task Logo_da_empresa_pode_ser_removida()
    {
        await M.X.Admin.Http.Enviar("DELETE", $"/empresas/{M.X.Id}/logo").Json(204);

        await Api.Anonimo().Enviar("GET", $"/empresas/{M.X.Id}/logo").Json(404);
        var empresa = await M.X.Admin.Http.Enviar("GET", $"/empresas/{M.X.Id}").Json(200);
        Assert.Equal(JsonValueKind.Null, empresa.GetProperty("logoUrl").ValueKind);
    }
}
