using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

public sealed class SimuladosTestes(ApiFixture api) : TesteDeApi(api)
{
    private static string[] Campos(JsonElement problema)
        => [.. problema.Em("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task Cria_lista_obtem_altera_e_exclui_um_simulado()
    {
        await using var c = await Cenario.CriarAsync(Api, M);

        var criado = await c.Gestor.Enviar("POST", "/simulados", c.NovoSimulado()).Json(201);
        var id = criado.Texto("id");
        Assert.Equal(1, criado.Em("codigo").GetInt32());
        Assert.Equal("Rascunho", criado.Texto("situacao"));
        Assert.False(criado.Em("temProva").GetBoolean());
        await c.CriarSimuladoAsync("Segunda prova", c.TurmaA);

        var lista = await c.Leitor.Enviar("GET", "/simulados?anoLetivo=2027&ordenar=nome").Json(200);
        Assert.Equal(2, lista.Em("total").GetInt32());
        var linha = lista.Em("itens")[0];
        Assert.Equal(id, linha.Texto("id"));
        Assert.Equal(2, linha.Em("quantidadeTurmas").GetInt32());
        // Três elegíveis na turma A (o transferido fica fora) e dois na B.
        Assert.Equal(5, linha.Em("participantes").GetInt32());
        Assert.Equal(0, linha.Em("cartoesLidos").GetInt32());
        Assert.Equal(JsonValueKind.Null, linha.Em("qtdQuestoes").ValueKind);
        Assert.Equal("2027-03-09", linha.Texto("periodoInicio"));

        Assert.Equal([id], (await c.Leitor.Enviar("GET", "/simulados?busca=diagnostica").Json(200)).Ids());
        Assert.Equal([id], (await c.Leitor.Enviar("GET", "/simulados?busca=1").Json(200)).Ids().Where(i => i == id));
        Assert.Empty((await c.Leitor.Enviar("GET", "/simulados?situacao=Encerrado").Json(200)).Ids());
        Assert.Empty((await c.Leitor.Enviar("GET", "/simulados?anoLetivo=2026").Json(200)).Ids());

        var detalhe = await c.Leitor.Enviar("GET", $"/simulados/{id}").Json(200);
        Assert.Equal([3, 2], detalhe.Em("turmas").EnumerateArray().Select(t => t.Em("alunos").GetInt32()));
        Assert.Equal("5º ano A", detalhe.Em("turmas")[0].Texto("nome"));
        Assert.Equal(c.TurmaA.UnidadeNome, detalhe.Em("turmas")[0].Texto("unidadeNome"));
        Assert.False(detalhe.Em("temProva").GetBoolean());
        Assert.False(detalhe.Em("gabaritoCompleto").GetBoolean());
        Assert.Equal(0, detalhe.Em("pendencias.revisao").GetInt32());
        Assert.Equal(0, detalhe.Em("pendenciasRevisao").GetInt32());
        Assert.Equal(0, detalhe.Em("cartoesLidos").GetInt32());

        var alterado = await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Diagnóstica revista", c.TurmaB)).Json(200);
        Assert.Equal("Diagnóstica revista", alterado.Texto("nome"));
        Assert.Equal([c.TurmaB.PublicId.ToString()], alterado.Em("turmas").EnumerateArray().Select(t => t.Texto("id")));

        await c.Gestor.Enviar("DELETE", $"/simulados/{id}").Json(204);
        await c.Gestor.Enviar("DELETE", $"/simulados/{id}").Json(204);
        Assert.DoesNotContain(id, (await c.Leitor.Enviar("GET", "/simulados").Json(200)).Ids());
        Assert.Equal([id], (await c.Leitor.Enviar("GET", "/simulados?ativo=false").Json(200)).Ids());
        await c.Leitor.Enviar("GET", $"/simulados/{id}").Json(200);
        await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado()).Json(409);
    }

    [Fact]
    public async Task Requisicoes_invalidas_respondem_400()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarSimuladoAsync();

        var vazio = await c.Gestor.Enviar("POST", "/simulados", new { }).Json(400);
        Assert.Equal(["anoLetivo", "nome", "periodoFim", "periodoInicio", "turmaIds"], Campos(vazio));

        var invertido = await c.Gestor.Enviar("POST", "/simulados", new
        {
            nome = "Prova",
            anoLetivo = 2027,
            periodoInicio = "2027-03-09",
            periodoFim = "2027-03-08",
            turmaIds = new[] { c.TurmaA.PublicId },
        }).Json(400);
        Assert.Equal(["periodoFim"], Campos(invertido));

        var desconhecida = await c.Gestor.Enviar("POST", "/simulados", new
        {
            nome = "Prova",
            anoLetivo = 2027,
            periodoInicio = "2027-03-09",
            periodoFim = "2027-03-13",
            turmaIds = new[] { Guid.NewGuid() },
        }).Json(400);
        Assert.Equal(["turmaIds"], Campos(desconhecida));

        var inativa = c.TurmaA with { Id = 9999, PublicId = Guid.CreateVersion7(), Ativo = false };
        c.Fonte.Turmas.Add((c.Tenant, inativa));
        Assert.Equal(["turmaIds"], Campos(await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Prova", inativa)).Json(400)));

        await c.Gestor.Enviar("PUT", $"/simulados/{id}", new { }).Json(400);
        await c.Gestor.Enviar("POST", $"/simulados/{id}/transicoes", new { }).Json(400);
        await c.Gestor.Enviar("POST", $"/simulados/{id}/transicoes", new { para = "Publicado" }).Json(400);
        await c.Leitor.Enviar("GET", "/simulados?tamanho=1000").Json(400);
        await c.Leitor.Enviar("GET", "/simulados?ordenar=situacao").Json(400);
        await c.Leitor.Enviar("GET", "/simulados/abc").Json(400);
        await c.Gestor.Enviar("DELETE", "/simulados/abc").Json(400);
    }

    [Fact]
    public async Task Transicoes_seguem_a_tabela_e_travam_o_que_nao_pode_mudar()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarSimuladoAsync();

        Assert.Equal("estado-invalido", (await c.TransicionarAsync(id, "EmAplicacao", status: 409)).Texto("codigo"));
        await c.TransicionarAsync(id, "Encerrado", status: 409);
        await c.Gestor.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito(letras: "ABCD ")).Json(200);
        await c.TransicionarAsync(id, "EmAplicacao", status: 409);
        await c.Gestor.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito()).Json(200);
        Assert.Equal("EmAplicacao", (await c.TransicionarAsync(id, "EmAplicacao")).Texto("situacao"));

        // Em aplicação: nome e período mudam; turmas e ano letivo não; e não se exclui.
        await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Novo nome")).Json(200);
        await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Novo nome", c.TurmaA)).Json(409);
        await c.Gestor.Enviar("PUT", $"/simulados/{id}", new
        {
            nome = "Novo nome",
            anoLetivo = 2028,
            periodoInicio = "2027-03-09",
            periodoFim = "2027-03-13",
            turmaIds = new[] { c.TurmaA.PublicId, c.TurmaB.PublicId },
        }).Json(409);
        await c.Gestor.Enviar("DELETE", $"/simulados/{id}").Json(409);

        var interno = await c.IdInternoAsync(id);
        c.Fonte.CartoesLidos[interno] = 3;
        await c.TransicionarAsync(id, "Rascunho", status: 409);

        c.Fonte.Pendencias[interno] = new PendenciasDeLeitura(2, 1, 0);
        var pendente = await c.TransicionarAsync(id, "Encerrado", status: 409);
        Assert.Equal("pendencias", pendente.Texto("codigo"));
        Assert.Equal("Há 2 cartões em revisão, 1 alerta aberto.", pendente.Texto("title"));
        var detalhe = await c.Gestor.Enviar("GET", $"/simulados/{id}").Json(200);
        Assert.Equal((2, 1, 2, 3), (
            detalhe.Em("pendencias.revisao").GetInt32(),
            detalhe.Em("pendencias.alertas").GetInt32(),
            detalhe.Em("pendenciasRevisao").GetInt32(),
            detalhe.Em("cartoesLidos").GetInt32()));
        Assert.Equal("Encerrado", (await c.TransicionarAsync(id, "Encerrado", confirmar: true)).Texto("situacao"));

        await c.Gestor.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado()).Json(409);
        await c.TransicionarAsync(id, "Rascunho", status: 409);
        await c.TransicionarAsync(id, "EmAplicacao");
        c.Fonte.CartoesLidos[interno] = 0;
        Assert.Equal("Rascunho", (await c.TransicionarAsync(id, "Rascunho")).Texto("situacao"));
    }

    [Theory]
    [InlineData("cartaoNaFila")]
    [InlineData("loteNaFila")]
    [InlineData("loteSemSimuladoNaFila")]
    public async Task Leitura_em_andamento_bloqueia_o_encerramento_e_a_volta_a_rascunho(string pendente)
    {
        await using var c = await Cenario.CriarAsync(Api, M, leituraReal: true);
        var id = await c.CriarComProvaAsync();
        var outro = await c.CriarComProvaAsync("Outro");
        await c.TransicionarAsync(id, "EmAplicacao");
        await c.TransicionarAsync(outro, "EmAplicacao");
        var usuario = await UsuarioInternoAsync(c);
        var simulado = pendente == "loteSemSimuladoNaFila" ? (long?)null : await c.IdInternoAsync(id);

        // O lote do outro simulado, também na fila, não interessa a este.
        c.Gravar(new Lote(c.Tenant, "L-20270309-900", null, await c.IdInternoAsync(outro), usuario, 1));
        var lote = c.Gravar(new Lote(c.Tenant, "L-20270309-001", null, simulado, usuario, 1));
        Cartao? cartao = null;
        if (pendente == "cartaoNaFila")
        {
            Alterar<Lote>(c, lote.Id, l => l.IniciarLeitura(1));
            var arquivo = c.Gravar(new LoteArquivo(c.Tenant, lote.Id, "turma.pdf", 1));
            cartao = c.Gravar(new Cartao(c.Tenant, 1, lote.Id, arquivo.Id, 1, simulado, "pagina.png"));
        }

        foreach (var para in new[] { "Encerrado", "Rascunho" })
        {
            var recusa = await c.TransicionarAsync(id, para, confirmar: true, status: 409);
            Assert.Equal("pendencias", recusa.Texto("codigo"));
        }

        if (cartao is null)
        {
            Alterar<Lote>(c, lote.Id, l => l.Falhar());
        }
        else
        {
            Alterar<Cartao>(c, cartao.Id, x => x.Falhar("Falhou."));
        }

        Assert.Equal("Encerrado", (await c.TransicionarAsync(id, "Encerrado", confirmar: true)).Texto("situacao"));
    }

    private async Task<long> UsuarioInternoAsync(Cenario c)
    {
        await using var escopo = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        return await escopo.ServiceProvider.GetRequiredService<AppDbContext>().Usuarios
            .Where(u => u.PublicId == Guid.Parse(M.A1.Admin.Id))
            .Select(u => u.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    private static void Alterar<T>(Cenario c, long id, Action<T> alterar)
        where T : Entidade
    {
        using var escopo = c.Fabrica.Services.CreateScope();
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
            .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.Leitor, null, string.Empty), c.Tenant);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        alterar(db.Set<T>().Single(e => e.Id == id));
        db.SaveChanges();
    }

    [Fact]
    public async Task Resumo_sem_participantes_abre_para_a_unidade_que_tem_turma_no_simulado()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var daUnidade = await c.CriarSimuladoAsync("Com turma da unidade", c.TurmaA, c.TurmaB);
        var deOutra = await c.CriarSimuladoAsync("Só da outra unidade", c.TurmaB);

        await c.Restrito.Enviar("GET", $"/simulados/{daUnidade}/resumo").Json(200);
        await c.Restrito.Enviar("GET", $"/simulados/{deOutra}/resumo").Json(404);
    }

    [Fact]
    public async Task Turma_sem_aluno_elegivel_nao_deixa_aplicar()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarComProvaAsync();
        c.Fonte.Alunos.RemoveAll(a => a.Aluno.TurmaId == c.TurmaB.Id);

        var erro = await c.TransicionarAsync(id, "EmAplicacao", status: 409);

        Assert.Equal("Há turma sem aluno elegível.", erro.Texto("title"));
    }

    [Fact]
    public async Task Perfil_insuficiente_responde_403()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarSimuladoAsync();

        foreach (var http in new[] { c.Leitor, c.Operador })
        {
            await http.Enviar("POST", "/simulados", c.NovoSimulado()).Json(403);
            await http.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado()).Json(403);
            await http.Enviar("DELETE", $"/simulados/{id}").Json(403);
            await http.Enviar("POST", $"/simulados/{id}/transicoes", new { para = "EmAplicacao" }).Json(403);
        }

        // Sem cliente ativo, nem as leituras passam.
        var semCliente = c.Fabrica.Como(M.X.Admin.Http);
        Assert.Equal("cliente-ativo-obrigatorio", (await semCliente.Enviar("GET", "/simulados").Json(403)).Texto("codigo"));
        await semCliente.Enviar("GET", $"/simulados/{id}").Json(403);
    }

    [Fact]
    public async Task Escopo_de_unidade_restringe_a_leitura_e_nega_a_escrita()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var comAsDuas = await c.CriarSimuladoAsync("Das duas unidades");
        var soDaOutra = await c.CriarSimuladoAsync("Só da outra unidade", c.TurmaB);
        var gestorRestrito = c.Fabrica.Como((await M.CriarContaAsync(M.X.Admin.Http, M.A1.Dominio, new
        {
            nome = "Gestor restrito",
            email = $"gestor-restrito-{M.Sufixo}@rede.test",
            perfil = "AdminCliente",
            vinculos = new[] { new { clienteId = M.A1.Id, unidadeId = M.A1.Unidade1 } },
        })).Http);

        var lista = await c.Restrito.Enviar("GET", "/simulados").Json(200);
        Assert.Equal([comAsDuas], lista.Ids());
        Assert.Equal(1, lista.Em("itens")[0].Em("quantidadeTurmas").GetInt32());
        Assert.Equal(3, lista.Em("itens")[0].Em("participantes").GetInt32());

        var detalhe = await c.Restrito.Enviar("GET", $"/simulados/{comAsDuas}").Json(200);
        Assert.Equal([c.TurmaA.PublicId.ToString()], detalhe.Em("turmas").EnumerateArray().Select(t => t.Texto("id")));
        await c.Restrito.Enviar("GET", $"/simulados/{soDaOutra}").Json(404);

        await gestorRestrito.Enviar("POST", "/simulados", c.NovoSimulado("Meu", c.TurmaA)).Json(403);
        await gestorRestrito.Enviar("PUT", $"/simulados/{comAsDuas}", c.NovoSimulado()).Json(403);
        await gestorRestrito.Enviar("DELETE", $"/simulados/{comAsDuas}").Json(403);
        await gestorRestrito.Enviar("POST", $"/simulados/{comAsDuas}/transicoes", new { para = "EmAplicacao" }).Json(403);
        await gestorRestrito.Enviar("PUT", $"/simulados/{comAsDuas}/prova", c.Gabarito()).Json(403);
        await gestorRestrito.Enviar("DELETE", $"/simulados/{soDaOutra}").Json(404);
    }
}
