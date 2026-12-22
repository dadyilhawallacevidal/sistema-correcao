using SistemaCorrecao.Infra.Jobs;
using Hangfire.Storage;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Infra.Dados;
using static SistemaCorrecao.Testes.Integracao.Cadastros.ApoioCadastros;

namespace SistemaCorrecao.Testes.Integracao.Cadastros;

public sealed class ImportacoesTestes(ApiFixture api) : TesteDeApi(api)
{
    private HttpClient Admin => M.A1.Admin.Http;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Envio_mapeamento_validacao_e_importacao_com_linhas_validas_e_invalidas()
    {
        var turma = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var existente = await Admin.CriarAlunoAsync(turma, "I-9", "Nome Antigo");
        var planilha = Planilha(
        [
            Linha("I-1", "Aluna Pronta"),
            Linha("I-2", "Aluno Com Aviso", nascimento: "31/02/2016"),
            Linha("", "Sem Matrícula"),
            Linha("I-1", "Repetido Exemplo"),
            Linha("I-9", "Nome Novo"),
            Linha("I-3", "Escola Errada", inep: "99999999"),
        ]);

        var enviada = await Admin.Enviar("POST", "/importacoes-alunos", Envio(planilha)).Json(201);
        var id = enviada.Texto("id");
        Assert.Equal(("Enviada", 6), (enviada.Texto("estado"), enviada.GetProperty("totalLinhas").GetInt32()));
        Assert.Equal(Cabecalho, enviada.GetProperty("colunas").EnumerateArray().Select(c => c.Texto("nome")));
        Assert.Equal("INEP", enviada.Texto("mapeamentoSugerido.Unidade"));
        await Admin.Enviar("GET", $"/importacoes-alunos/{id}/relatorio.csv").Json(409);
        await Admin.Enviar("POST", $"/importacoes-alunos/{id}/confirmar", new { ignorarAvisos = false }).Json(409);

        using var mapear = await Admin.Enviar("PUT", $"/importacoes-alunos/{id}/mapeamento", Mapeamento(true));
        Assert.Equal(202, (int)mapear.StatusCode);
        var job = JsonDocument.Parse(await mapear.Content.ReadAsStringAsync(Ct)).RootElement.Texto("jobId");
        Assert.Equal($"/api/v1/jobs/{job}", mapear.Headers.Location!.OriginalString);

        var validada = await Admin.EsperarImportacaoAsync(id, "Validada");
        Assert.Equal(
            (1, 2, 3, job, "alunos.xlsx"),
            (validada.GetProperty("prontas").GetInt32(), validada.GetProperty("avisos").GetInt32(),
                validada.GetProperty("erros").GetInt32(), validada.Texto("jobId"), validada.Texto("nomeArquivo")));
        Assert.Equal("MATRICULA", validada.Texto("mapeamento.Matricula"));
        Assert.Equal(8, validada.GetProperty("colunas").GetArrayLength());

        var erros = await Admin.Enviar("GET", $"/importacoes-alunos/{id}/linhas?resultado=Erro").Json(200);
        Assert.Equal(3, erros.GetProperty("total").GetInt32());
        Assert.Equal(
            [4, 5, 7], erros.GetProperty("itens").EnumerateArray().Select(l => l.GetProperty("linha").GetInt32()));
        var semMatricula = erros.GetProperty("itens")[0];
        Assert.Equal("Ignorar", semMatricula.Texto("acao"));
        Assert.Equal("matricula", semMatricula.GetProperty("mensagens")[0].Texto("campo"));

        using var relatorio = await Admin.Enviar("GET", $"/importacoes-alunos/{id}/relatorio.csv");
        Assert.Equal(200, (int)relatorio.StatusCode);
        Assert.Equal("text/csv", relatorio.Content.Headers.ContentType!.MediaType);
        Assert.Equal("importacao-relatorio.csv", relatorio.Content.Headers.ContentDisposition!.FileName!.Trim('"'));
        var csv = await relatorio.Content.ReadAsStringAsync(Ct);
        Assert.Contains("linha;matricula;nome;resultado;acao;mensagens", csv);
        Assert.Contains("Matrícula repetida no arquivo.", csv);

        await Admin.Enviar("POST", $"/importacoes-alunos/{id}/confirmar", new { ignorarAvisos = false }).Json(202);
        var concluida = await Admin.EsperarImportacaoAsync(id, "Concluida");
        Assert.Equal(3, concluida.GetProperty("importadas").GetInt32());

        var alunos = await Admin.Enviar("GET", "/alunos?ordenar=matricula").Json(200);
        Assert.Equal(
            ["I-1", "I-2", "I-9"], alunos.GetProperty("itens").EnumerateArray().Select(a => a.Texto("matricula")));
        var atualizado = await Admin.Enviar("GET", $"/alunos/{existente}").Json(200);
        Assert.Equal("Nome Novo", atualizado.Texto("nome"));
        await Admin.Enviar("DELETE", $"/importacoes-alunos/{id}").Json(409);
    }

    [Fact]
    public async Task Ignorar_avisos_importa_so_as_prontas()
    {
        await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var id = await Admin.EnviarPlanilhaAsync(Linha("P-1"), Linha("P-2", situacao: "Formado"));
        await Admin.ValidarImportacaoAsync(id);

        await Admin.Enviar("POST", $"/importacoes-alunos/{id}/confirmar", new { ignorarAvisos = true }).Json(202);
        var concluida = await Admin.EsperarImportacaoAsync(id, "Concluida");

        Assert.Equal(1, concluida.GetProperty("importadas").GetInt32());
    }

    [Fact]
    public async Task Matricula_cadastrada_depois_da_validacao_exige_validar_de_novo()
    {
        var turma = await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var id = await Admin.EnviarPlanilhaAsync(Linha("V-1"));
        await Admin.ValidarImportacaoAsync(id);
        await Admin.CriarAlunoAsync(turma, "v-1");

        var recusa = await Admin
            .Enviar("POST", $"/importacoes-alunos/{id}/confirmar", new { ignorarAvisos = false }).Json(409);

        Assert.Equal("estado-invalido", recusa.Texto("codigo"));
        var revalidada = await Admin.ValidarImportacaoAsync(id);
        Assert.Equal(1, revalidada.GetProperty("erros").GetInt32());
    }

    [Fact]
    public async Task Recusa_envio_e_mapeamento_invalidos()
    {
        var planilha = Planilha([Linha("E-1")]);

        var semAno = await Admin.Enviar("POST", "/importacoes-alunos", Envio(planilha, null)).Json(400);
        Assert.Equal(["anoLetivo"], semAno.Erros());
        var semArquivo = await Admin.Enviar("POST", "/importacoes-alunos", Envio(null)).Json(400);
        Assert.Equal(["arquivo"], semArquivo.Erros());
        var vazia = await Admin.Enviar("POST", "/importacoes-alunos", Envio(Planilha([]))).Json(400);
        Assert.Equal(["arquivo"], vazia.Erros());
        var csv = await Admin
            .Enviar("POST", "/importacoes-alunos", Envio("MATRICULA;NOME\n1;Ana"u8.ToArray())).Json(415);
        Assert.Equal("tipo-nao-suportado", csv.Texto("codigo"));
        await Admin.Enviar("POST", "/importacoes-alunos", new { anoLetivo = 2027 }).Json(415);
        await Admin.Enviar("POST", "/importacoes-alunos", Envio(new byte[(20 * 1024 * 1024) + 1])).Json(413);

        var id = await Admin.EnviarPlanilhaAsync(Linha("E-1"));
        var incompleto = await Admin.Enviar(
            "PUT", $"/importacoes-alunos/{id}/mapeamento",
            new { mapeamento = new { Matricula = "MATRICULA", Nome = "NAO EXISTE" } }).Json(400);
        Assert.Equal(
            ["mapeamento.Nome", "mapeamento.Serie", "mapeamento.Turma", "mapeamento.Turno", "mapeamento.Unidade"],
            incompleto.Erros());
        await Admin.Enviar("GET", $"/importacoes-alunos/{id}/linhas?resultado=Talvez").Json(400);
    }

    [Fact]
    public async Task Aceita_planilha_maior_que_o_limite_padrao_de_corpo()
    {
        var planilha = Planilha(
            Enumerable.Range(1, 6000).Select(i => new[]
            {
                $"G-{i}", Guid.NewGuid().ToString(), Guid.NewGuid().ToString(), Guid.NewGuid().ToString(),
            }),
            ["MATRICULA", "NOME", "OBS1", "OBS2"]);
        Assert.True(planilha.Length > 256 * 1024, $"Só {planilha.Length} bytes.");

        var enviada = await Admin.Enviar("POST", "/importacoes-alunos", Envio(planilha)).Json(201);

        Assert.Equal(6000, enviada.GetProperty("totalLinhas").GetInt32());
    }

    [Fact]
    public async Task Envio_novo_apaga_o_conteudo_do_que_terminou_ha_mais_de_30_dias()
    {
        await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var antiga = await Admin.EnviarPlanilhaAsync(Linha("X-1"));
        await Admin.ValidarImportacaoAsync(antiga);
        await Admin.Enviar("POST", $"/importacoes-alunos/{antiga}/confirmar", new { ignorarAvisos = false }).Json(202);
        await Admin.EsperarImportacaoAsync(antiga, "Concluida");
        await using (var escopo = await Api.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var haMuito = DateTime.UtcNow.AddDays(-31);
            await escopo.ServiceProvider.GetRequiredService<AppDbContext>().Set<ImportacaoAlunos>()
                .Where(i => i.PublicId == Guid.Parse(antiga))
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.FinalizadaEm, haMuito), Ct);
        }

        await Admin.EnviarPlanilhaAsync(Linha("X-2"));

        var expurgada = await Admin.Enviar("GET", $"/importacoes-alunos/{antiga}").Json(200);
        Assert.Equal(1, expurgada.GetProperty("importadas").GetInt32());
        Assert.Empty(expurgada.GetProperty("colunas").EnumerateArray());
        var linhas = await Admin.Enviar("GET", $"/importacoes-alunos/{antiga}/linhas").Json(200);
        Assert.Equal(0, linhas.GetProperty("total").GetInt32());
        await Admin.Enviar("GET", $"/importacoes-alunos/{antiga}/relatorio.csv").Json(409);
    }

    [Fact]
    public async Task A_rodada_diaria_expurga_sem_precisar_de_envio_novo()
    {
        await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var antiga = await Admin.EnviarPlanilhaAsync(Linha("D-1"));
        await Admin.ValidarImportacaoAsync(antiga);
        await Admin.Enviar("POST", $"/importacoes-alunos/{antiga}/confirmar", new { ignorarAvisos = false }).Json(202);
        await Admin.EsperarImportacaoAsync(antiga, "Concluida");
        await using (var escopo = await Api.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var haMuito = DateTime.UtcNow.AddDays(-31);
            await escopo.ServiceProvider.GetRequiredService<AppDbContext>().Set<ImportacaoAlunos>()
                .Where(i => i.PublicId == Guid.Parse(antiga))
                .ExecuteUpdateAsync(s => s.SetProperty(i => i.FinalizadaEm, haMuito), Ct);
        }

        await using (var rodada = Api.Fabrica.Services.CreateAsyncScope())
        {
            using var conexao = rodada.ServiceProvider.GetRequiredService<JobStorage>().GetConnection();
            Assert.Contains(conexao.GetRecurringJobs(), j => j.Id == ExecutorDeTarefasDiarias.Id);
            await rodada.ServiceProvider.GetRequiredService<ExecutorDeTarefasDiarias>().ExecutarAsync("default", Ct);
        }

        var expurgada = await Admin.Enviar("GET", $"/importacoes-alunos/{antiga}").Json(200);
        Assert.Equal(1, expurgada.GetProperty("importadas").GetInt32());
        Assert.Empty(expurgada.GetProperty("colunas").EnumerateArray());
        Assert.Equal(0, (await Admin.Enviar("GET", $"/importacoes-alunos/{antiga}/linhas").Json(200))
            .GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task A_rodada_diaria_cancela_e_expurga_a_importacao_abandonada_ha_mais_de_7_dias()
    {
        await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var enviada = await Admin.EnviarPlanilhaAsync(Linha("E-1"));
        var validada = await Admin.EnviarPlanilhaAsync(Linha("V-1"));
        await Admin.ValidarImportacaoAsync(validada);
        var recente = await Admin.EnviarPlanilhaAsync(Linha("R-1"));
        await using (var escopo = await Api.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var importacoes = escopo.ServiceProvider.GetRequiredService<AppDbContext>().Set<ImportacaoAlunos>();
            async Task Envelhecer(string id, int dias)
            {
                var criadoEm = DateTime.UtcNow.AddDays(-dias);
                await importacoes.Where(i => i.PublicId == Guid.Parse(id))
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.CriadoEm, criadoEm), Ct);
            }

            await Envelhecer(enviada, 8);
            await Envelhecer(validada, 8);
            await Envelhecer(recente, 6);
        }

        await using (var rodada = Api.Fabrica.Services.CreateAsyncScope())
        {
            await rodada.ServiceProvider.GetRequiredService<ExecutorDeTarefasDiarias>().ExecutarAsync("default", Ct);
        }

        foreach (var id in new[] { enviada, validada })
        {
            var expurgada = await Admin.Enviar("GET", $"/importacoes-alunos/{id}").Json(200);
            Assert.Equal("Cancelada", expurgada.Texto("estado"));
            Assert.Empty(expurgada.GetProperty("colunas").EnumerateArray());
        }

        var mantida = await Admin.Enviar("GET", $"/importacoes-alunos/{recente}").Json(200);
        Assert.Equal("Enviada", mantida.Texto("estado"));
        Assert.NotEmpty(mantida.GetProperty("colunas").EnumerateArray());
    }

    [Fact]
    public async Task Cancelar_apaga_o_conteudo_e_nada_grava()
    {
        await Admin.CriarTurmaAsync(M.A1.Unidade1);
        var id = await Admin.EnviarPlanilhaAsync(Linha("C-1"));
        await Admin.ValidarImportacaoAsync(id);

        await Admin.Enviar("DELETE", $"/importacoes-alunos/{id}").Json(204);

        var cancelada = await Admin.Enviar("GET", $"/importacoes-alunos/{id}").Json(200);
        Assert.Equal("Cancelada", cancelada.Texto("estado"));
        Assert.Empty(cancelada.GetProperty("colunas").EnumerateArray());
        var linhas = await Admin.Enviar("GET", $"/importacoes-alunos/{id}/linhas").Json(200);
        Assert.Equal(0, linhas.GetProperty("total").GetInt32());
        await Admin.Enviar("GET", $"/importacoes-alunos/{id}/relatorio.csv").Json(409);
        await Admin.Enviar("PUT", $"/importacoes-alunos/{id}/mapeamento", Mapeamento()).Json(409);
        await Admin.Enviar("DELETE", $"/importacoes-alunos/{id}").Json(409);
        Assert.Empty((await Admin.Enviar("GET", "/alunos").Json(200)).Ids());
    }

    [Fact]
    public async Task Outro_cliente_nao_alcanca_a_importacao()
    {
        var id = await Admin.EnviarPlanilhaAsync(Linha("O-1"));
        var deFora = M.B.Admin.Http;

        await deFora.Enviar("GET", $"/importacoes-alunos/{id}").Json(404);
        await deFora.Enviar("PUT", $"/importacoes-alunos/{id}/mapeamento", Mapeamento()).Json(404);
        await deFora.Enviar("GET", $"/importacoes-alunos/{id}/linhas").Json(404);
        await deFora.Enviar("GET", $"/importacoes-alunos/{id}/relatorio.csv").Json(404);
        await deFora.Enviar("POST", $"/importacoes-alunos/{id}/confirmar", new { ignorarAvisos = false }).Json(404);
        await deFora.Enviar("DELETE", $"/importacoes-alunos/{id}").Json(404);
        Assert.Equal("Enviada", (await Admin.Enviar("GET", $"/importacoes-alunos/{id}").Json(200)).Texto("estado"));
    }

    [Fact]
    public async Task Leitor_e_quem_nao_tem_cliente_ativo_nao_importam()
    {
        var id = await Admin.EnviarPlanilhaAsync(Linha("N-1"));

        foreach (var http in new[] { M.A1.Leitor.Http, M.Geral })
        {
            await http.Enviar("POST", "/importacoes-alunos", Envio(Planilha([Linha("N-2")]))).Json(403);
            await http.Enviar("GET", $"/importacoes-alunos/{id}").Json(403);
            await http.Enviar("PUT", $"/importacoes-alunos/{id}/mapeamento", Mapeamento()).Json(403);
            await http.Enviar("GET", $"/importacoes-alunos/{id}/linhas").Json(403);
            await http.Enviar("GET", $"/importacoes-alunos/{id}/relatorio.csv").Json(403);
            await http.Enviar("POST", $"/importacoes-alunos/{id}/confirmar", new { ignorarAvisos = false }).Json(403);
            await http.Enviar("DELETE", $"/importacoes-alunos/{id}").Json(403);
        }
    }

    [Fact]
    public async Task Restrito_a_unidade_importa_so_para_ela_e_ve_so_as_proprias()
    {
        await Admin.CriarTurmaAsync(M.A1.Unidade1);
        await Admin.CriarTurmaAsync(M.A1.Unidade2);
        var restrito = M.Restrito.Http;
        var doAdmin = await Admin.EnviarPlanilhaAsync(Linha("S-0"));

        var id = await restrito.EnviarPlanilhaAsync(Linha("S-1"), Linha("S-2", inep: Inep2));
        var validada = await restrito.ValidarImportacaoAsync(id);

        Assert.Equal(
            (1, 1), (validada.GetProperty("prontas").GetInt32(), validada.GetProperty("erros").GetInt32()));
        await restrito.Enviar("GET", $"/importacoes-alunos/{doAdmin}").Json(404);
        await Admin.Enviar("GET", $"/importacoes-alunos/{id}").Json(200);
    }
}
