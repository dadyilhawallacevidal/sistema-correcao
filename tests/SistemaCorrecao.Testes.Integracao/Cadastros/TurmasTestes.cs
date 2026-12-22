using static SistemaCorrecao.Testes.Integracao.Cadastros.ApoioCadastros;

namespace SistemaCorrecao.Testes.Integracao.Cadastros;

public sealed class TurmasTestes(ApiFixture api) : TesteDeApi(api)
{
    private HttpClient Admin => M.A1.Admin.Http;

    [Fact]
    public async Task Criar_obter_listar_atualizar_e_desativar()
    {
        using var resposta = await Admin.Enviar("POST", "/turmas", Turma(M.A1.Unidade1));
        Assert.Equal(201, (int)resposta.StatusCode);
        var criada = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken))
            .RootElement;
        var id = criada.Texto("id");
        Assert.Equal($"/api/v1/turmas/{id}", resposta.Headers.Location!.OriginalString);
        Assert.Equal("Escola a11", criada.Texto("unidadeNome"));
        Assert.True(criada.GetProperty("codigo").GetInt32() > 0);
        Assert.Equal(0, criada.GetProperty("quantidadeAlunos").GetInt32());
        var outra = await Admin.CriarTurmaAsync(M.A1.Unidade2, "A", "4º ano");

        await Admin.CriarAlunoAsync(id, "T-1");
        var obtida = await Admin.Enviar("GET", $"/turmas/{id}").Json(200);
        Assert.Equal(1, obtida.GetProperty("quantidadeAlunos").GetInt32());

        var porNome = await M.A1.Leitor.Http.Enviar("GET", "/turmas?ordenar=nome").Json(200);
        Assert.Equal([outra, id], porNome.Ids());
        var porSerie = await Admin.Enviar("GET", "/turmas?ordenar=-serie").Json(200);
        Assert.Equal([id, outra], porSerie.Ids());
        var filtrada = await Admin.Enviar(
            "GET", $"/turmas?unidadeId={M.A1.Unidade1}&anoLetivo=2027&serie=5º ano&turno=Matutino&ativo=true").Json(200);
        Assert.Equal([id], filtrada.Ids());
        // Sem acento e sem caixa.
        Assert.Equal([id], (await Admin.Enviar("GET", "/turmas?busca=5º ANO").Json(200)).Ids());

        var alterada = await Admin.Enviar(
            "PUT", $"/turmas/{outra}", Turma(M.A1.Unidade2, "C", "4º ano", turno: "Vespertino")).Json(200);
        Assert.Equal(("C", "Vespertino"), (alterada.Texto("nome"), alterada.Texto("turno")));

        await Admin.Enviar("DELETE", $"/turmas/{outra}").Json(204);
        var desativada = await Admin.Enviar("GET", $"/turmas/{outra}").Json(200);
        Assert.False(desativada.GetProperty("ativo").GetBoolean());
    }

    [Fact]
    public async Task Recusa_dados_invalidos()
    {
        var vazio = await Admin.Enviar("POST", "/turmas", new { anoLetivo = 1999, serie = "", nome = "" }).Json(400);
        Assert.Equal(["anoLetivo", "nome", "serie", "turno", "unidadeId"], vazio.Erros());
        await Admin.Enviar("GET", "/turmas?ordenar=codigo").Json(400);
        await Admin.Enviar("GET", "/turmas?turno=Madrugada").Json(400);

        var id = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var troca = await Admin.Enviar("PUT", $"/turmas/{id}", Turma(M.A1.Unidade2)).Json(400);
        Assert.Equal(["unidadeId"], troca.Erros());
    }

    [Fact]
    public async Task Turma_repetida_ou_com_aluno_ativo_responde_409()
    {
        var id = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var repetida = await Admin.Enviar("POST", "/turmas", Turma(M.A1.Unidade1, "b")).Json(409);
        Assert.Equal("duplicado", repetida.Texto("codigo"));

        var aluno = await Admin.CriarAlunoAsync(id, "T-2");
        var excluir = await Admin.Enviar("DELETE", $"/turmas/{id}").Json(409);
        Assert.Equal("turma-com-alunos", excluir.Texto("codigo"));
        await Admin.Enviar("PUT", $"/turmas/{id}", Turma(M.A1.Unidade1, ativo: false)).Json(409);

        await Admin.Enviar("DELETE", $"/alunos/{aluno}").Json(204);
        await Admin.Enviar("DELETE", $"/turmas/{id}").Json(204);
    }

    [Fact]
    public async Task Outro_cliente_nao_alcanca_nem_usa_a_unidade_alheia()
    {
        var id = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var deFora = M.B.Admin.Http;

        await deFora.Enviar("GET", $"/turmas/{id}").Json(404);
        await deFora.Enviar("PUT", $"/turmas/{id}", Turma(M.B.Unidade1)).Json(404);
        await deFora.Enviar("DELETE", $"/turmas/{id}").Json(404);
        Assert.Empty((await deFora.Enviar("GET", "/turmas").Json(200)).Ids());
        Assert.Empty((await deFora.Enviar("GET", $"/turmas?unidadeId={M.A1.Unidade1}").Json(200)).Ids());
        var plantada = await deFora.Enviar("POST", "/turmas", Turma(M.A1.Unidade1)).Json(400);
        Assert.Equal(["unidadeId"], plantada.Erros());
        await Admin.Enviar("GET", $"/turmas/{id}").Json(200);
    }

    [Fact]
    public async Task Leitor_nao_grava_e_sem_cliente_ativo_nada_e_lido()
    {
        var id = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var leitor = M.A1.Leitor.Http;

        await leitor.Enviar("GET", $"/turmas/{id}").Json(200);
        await leitor.Enviar("POST", "/turmas", Turma(M.A1.Unidade1, "C")).Json(403);
        await leitor.Enviar("PUT", $"/turmas/{id}", Turma(M.A1.Unidade1, "C")).Json(403);
        await leitor.Enviar("DELETE", $"/turmas/{id}").Json(403);
        await M.Geral.Enviar("GET", "/turmas").Json(403);
    }

    [Fact]
    public async Task Restrito_a_unidade_so_ve_e_cria_na_propria()
    {
        var propria = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var alheia = await Admin.CriarTurmaAsync(M.A1.Unidade2);
        var restrito = M.Restrito.Http;

        Assert.Equal([propria], (await restrito.Enviar("GET", "/turmas").Json(200)).Ids());
        await restrito.Enviar("GET", $"/turmas/{alheia}").Json(404);
        await restrito.Enviar("PUT", $"/turmas/{alheia}", Turma(M.A1.Unidade2)).Json(404);
        await restrito.Enviar("DELETE", $"/turmas/{alheia}").Json(404);
        await restrito.Enviar("POST", "/turmas", Turma(M.A1.Unidade2, "C")).Json(404);
        await restrito.Enviar("POST", "/turmas", Turma(M.A1.Unidade1, "C")).Json(201);
    }
}
