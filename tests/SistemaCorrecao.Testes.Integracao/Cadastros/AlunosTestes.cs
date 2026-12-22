using static SistemaCorrecao.Testes.Integracao.Cadastros.ApoioCadastros;

namespace SistemaCorrecao.Testes.Integracao.Cadastros;

public sealed class AlunosTestes(ApiFixture api) : TesteDeApi(api)
{
    private HttpClient Admin => M.A1.Admin.Http;

    [Fact]
    public async Task Criar_obter_listar_mover_e_desativar()
    {
        var turma = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var destino = await Admin.CriarTurmaAsync(M.A1.Unidade2, "C", "4º ano", 2026);

        var criado = await Admin.Enviar("POST", "/alunos", Aluno("2019004471", turma, "João da Silva")).Json(201);
        var id = criado.Texto("id");
        Assert.Equal(
            ("5º ano B", "Escola a11", "Ativo", "2016-05-10"),
            (criado.Texto("turmaNome"), criado.Texto("unidadeNome"), criado.Texto("situacao"),
                criado.Texto("dataNascimento")));
        var outro = await Admin.CriarAlunoAsync(destino, "9000", "Zélia Exemplo");

        var obtido = await M.A1.Leitor.Http.Enviar("GET", $"/alunos/{id}").Json(200);
        Assert.Equal("2019004471", obtido.Texto("matricula"));
        Assert.Equal([id, outro], (await Admin.Enviar("GET", "/alunos").Json(200)).Ids());
        Assert.Equal([id, outro], (await Admin.Enviar("GET", "/alunos?ordenar=matricula").Json(200)).Ids());
        Assert.Equal([outro, id], (await Admin.Enviar("GET", "/alunos?ordenar=-criadoEm").Json(200)).Ids());
        Assert.Equal([id], (await Admin.Enviar("GET", "/alunos?busca=joao").Json(200)).Ids());
        Assert.Equal([id], (await Admin.Enviar("GET", "/alunos?busca=004471").Json(200)).Ids());
        Assert.Equal([id], (await Admin.Enviar("GET", $"/alunos?turmaId={turma}&situacao=Ativo").Json(200)).Ids());
        Assert.Equal([outro], (await Admin.Enviar("GET", $"/alunos?unidadeId={M.A1.Unidade2}").Json(200)).Ids());
        Assert.Equal([outro], (await Admin.Enviar("GET", "/alunos?anoLetivo=2026&ativo=true").Json(200)).Ids());

        var movido = await Admin.Enviar(
            "PUT", $"/alunos/{id}", Aluno("2019004472", destino, "João da Silva", null, "Transferido", true)).Json(200);
        Assert.Equal(
            ("2019004472", "4º ano C", "Transferido", JsonValueKind.Null),
            (movido.Texto("matricula"), movido.Texto("turmaNome"), movido.Texto("situacao"),
                movido.GetProperty("dataNascimento").ValueKind));

        await Admin.Enviar("DELETE", $"/alunos/{id}").Json(204);
        var desativado = await Admin.Enviar("GET", $"/alunos/{id}").Json(200);
        Assert.False(desativado.GetProperty("ativo").GetBoolean());
        Assert.Equal([id], (await Admin.Enviar("GET", "/alunos?ativo=false").Json(200)).Ids());
    }

    [Fact]
    public async Task Recusa_dados_invalidos_e_matricula_repetida()
    {
        var turma = await Admin.CriarTurmaAsync(M.A1.Unidade1);

        var invalido = await Admin.Enviar("POST", "/alunos", new { matricula = "1;2", nome = "Al" }).Json(400);
        Assert.Equal(["matricula", "nome", "turmaId"], invalido.Erros());
        var semTurma = await Admin.Enviar("POST", "/alunos", Aluno("A-1", Guid.NewGuid().ToString())).Json(400);
        Assert.Equal(["turmaId"], semTurma.Erros());
        await Admin.Enviar("GET", "/alunos?ordenar=turma").Json(400);
        await Admin.Enviar("GET", "/alunos?situacao=Formado").Json(400);

        await Admin.CriarAlunoAsync(turma, "abc-1");
        var repetida = await Admin.Enviar("POST", "/alunos", Aluno("ABC-1", turma)).Json(409);
        Assert.Equal("duplicado", repetida.Texto("codigo"));
        var outro = await Admin.CriarAlunoAsync(turma, "abc-2");
        await Admin.Enviar("PUT", $"/alunos/{outro}", Aluno("abc-1", turma)).Json(409);
    }

    [Fact]
    public async Task Outro_cliente_nao_alcanca_o_aluno_e_pode_repetir_a_matricula()
    {
        var turma = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var id = await Admin.CriarAlunoAsync(turma, "R-1");
        var deFora = M.B.Admin.Http;
        var turmaDeFora = await deFora.CriarTurmaAsync(M.B.Unidade1);

        await deFora.Enviar("GET", $"/alunos/{id}").Json(404);
        await deFora.Enviar("PUT", $"/alunos/{id}", Aluno("R-1", turmaDeFora)).Json(404);
        await deFora.Enviar("DELETE", $"/alunos/{id}").Json(404);
        Assert.Empty((await deFora.Enviar("GET", "/alunos?busca=R-1").Json(200)).Ids());
        var plantado = await deFora.Enviar("POST", "/alunos", Aluno("R-2", turma)).Json(400);
        Assert.Equal(["turmaId"], plantado.Erros());
        await deFora.CriarAlunoAsync(turmaDeFora, "R-1");
        Assert.True((await Admin.Enviar("GET", $"/alunos/{id}").Json(200)).GetProperty("ativo").GetBoolean());
    }

    [Fact]
    public async Task Leitor_nao_grava_e_sem_cliente_ativo_nada_e_lido()
    {
        var turma = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var id = await Admin.CriarAlunoAsync(turma, "L-1");
        var leitor = M.A1.Leitor.Http;

        await leitor.Enviar("POST", "/alunos", Aluno("L-2", turma)).Json(403);
        await leitor.Enviar("PUT", $"/alunos/{id}", Aluno("L-1", turma)).Json(403);
        await leitor.Enviar("DELETE", $"/alunos/{id}").Json(403);
        await M.Geral.Enviar("GET", $"/alunos/{id}").Json(403);
    }

    [Fact]
    public async Task Restrito_a_unidade_so_alcanca_os_alunos_dela()
    {
        var propria = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var alheia = await Admin.CriarTurmaAsync(M.A1.Unidade2);
        var meu = await Admin.CriarAlunoAsync(propria, "U-1");
        var deles = await Admin.CriarAlunoAsync(alheia, "U-2");
        var restrito = M.Restrito.Http;

        Assert.Equal([meu], (await restrito.Enviar("GET", "/alunos").Json(200)).Ids());
        await restrito.Enviar("GET", $"/alunos/{deles}").Json(404);
        await restrito.Enviar("DELETE", $"/alunos/{deles}").Json(404);
        var mover = await restrito.Enviar("PUT", $"/alunos/{meu}", Aluno("U-1", alheia)).Json(400);
        Assert.Equal(["turmaId"], mover.Erros());
        await restrito.Enviar("POST", "/alunos", Aluno("U-3", alheia)).Json(400);
        await restrito.Enviar("POST", "/alunos", Aluno("U-3", propria)).Json(201);
    }
}
