using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Testes.Integracao.Resultados;

public sealed class RotasResultados : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas =>
    [
        "GET simulados/{id}/resultados.csv",
        "GET simulados/{id}/resultados.xlsx",
        "GET simulados/{id}/resultados",
        "GET simulados/{id}/resultados/{alunoId}",
        "GET simulados/{id}/resumo",
        "GET simulados/{id}/resumo/turmas",
        "GET simulados/{id}/resumo/unidades",
        "POST simulados/{id}/recalcular",
    ];
}

public sealed class ResultadosTestes(ApiFixture api) : TesteDeApi(api)
{
    private static readonly string[] Leituras =
        ["resultados", "resumo", "resumo/turmas", "resumo/unidades", "resultados.csv", "resultados.xlsx"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<CenarioDeResultados> CenarioAsync() => CenarioDeResultados.CriarAsync(Api, M);

    private async Task<CenarioDeResultados> CorrigidoAsync()
    {
        var cenario = await CenarioAsync();
        await cenario.CorrigirAsync();
        return cenario;
    }

    private static decimal? Numero(JsonElement json, string caminho)
        => json.Em(caminho).ValueKind == JsonValueKind.Null ? null : json.Em(caminho).GetDecimal();

    private static List<string> Nomes(JsonElement pagina)
        => [.. pagina.GetProperty("itens").EnumerateArray().Select(i => i.Texto("nome"))];

    [Fact]
    public async Task Listagem_traz_todos_os_participantes_com_nota_e_disciplinas()
    {
        await using var c = await CorrigidoAsync();

        var pagina = await c.Admin.Enviar("GET", c.Rota("resultados")).Json(200);

        Assert.Equal(4, pagina.Em("total").GetInt32());
        Assert.Equal(["=Davi Exemplo", "Ana Exemplo", "Bruno Exemplo", "Carla Exemplo"], Nomes(pagina));
        var itens = pagina.GetProperty("itens").EnumerateArray().ToDictionary(i => i.Texto("nome"));

        var ana = itens["Ana Exemplo"];
        Assert.Equal(c.AlunoId(c.Ana).ToString(), ana.Texto("alunoId"));
        Assert.Equal("2019000001", ana.Texto("matricula"));
        Assert.Equal("5º ano A", ana.Texto("turmaNome"));
        Assert.Equal("Corrigido", ana.Texto("situacao"));
        Assert.Equal(10m, Numero(ana, "nota"));
        Assert.Equal(10m, Numero(ana, "notaMaxima"));
        Assert.Equal(4, ana.Em("acertos").GetInt32());
        Assert.Equal(JsonValueKind.Null, ana.Em("motivo").ValueKind);
        Assert.NotEqual(Guid.Empty, ana.Em("cartaoId").GetGuid());
        Assert.Equal(
            ["Língua Portuguesa", "Matemática"],
            ana.GetProperty("disciplinas").EnumerateArray().Select(d => d.Texto("disciplina")));

        var bruno = itens["Bruno Exemplo"];
        Assert.Equal(7.50m, Numero(bruno, "nota"));
        Assert.Equal((3, 1), (bruno.Em("acertos").GetInt32(), bruno.Em("rasuras").GetInt32()));
        var matematica = bruno.GetProperty("disciplinas").EnumerateArray().Last();
        Assert.Equal(5m, Numero(matematica, "nota"));
        Assert.Equal((1m, 2m), (Numero(matematica, "pontos"), Numero(matematica, "pontosPossiveis")));

        var carla = itens["Carla Exemplo"];
        Assert.Equal("NaoCorrigido", carla.Texto("situacao"));
        Assert.Equal("ausente", carla.Texto("motivo"));
        Assert.Null(Numero(carla, "nota"));
        Assert.Null(Numero(carla, "acertos"));
        Assert.Empty(carla.GetProperty("disciplinas").EnumerateArray());

        var davi = itens["=Davi Exemplo"];
        Assert.Equal("SemCartao", davi.Texto("situacao"));
        Assert.Equal(JsonValueKind.Null, davi.Em("cartaoId").ValueKind);
    }

    [Fact]
    public async Task Listagem_filtra_busca_ordena_e_pagina()
    {
        await using var c = await CorrigidoAsync();

        async Task<List<string>> Com(string consulta)
            => Nomes(await c.Admin.Enviar("GET", c.Rota($"resultados?{consulta}")).Json(200));

        Assert.Equal(["Ana Exemplo", "Bruno Exemplo"], await Com($"turmaId={c.TurmaId("A")}"));
        Assert.Equal(["=Davi Exemplo", "Carla Exemplo"], await Com($"unidadeId={c.UnidadeId(2)}"));
        Assert.Equal(["Carla Exemplo"], await Com("situacao=NaoCorrigido"));
        Assert.Equal(["=Davi Exemplo"], await Com("situacao=SemCartao"));
        Assert.Equal(["Bruno Exemplo"], await Com("busca=000002"));
        Assert.Equal(["Carla Exemplo"], await Com("busca=CARLA"));
        // Sem nota vai para o fim nos dois sentidos.
        Assert.Equal(["Ana Exemplo", "Bruno Exemplo", "=Davi Exemplo", "Carla Exemplo"], await Com("ordenar=-nota"));
        Assert.Equal(["Bruno Exemplo", "Ana Exemplo", "=Davi Exemplo", "Carla Exemplo"], await Com("ordenar=nota"));
        Assert.Equal("Carla Exemplo", (await Com("ordenar=-matricula"))[1]);
        Assert.Equal(["Bruno Exemplo"], await Com("tamanho=1&pagina=3"));
        Assert.Empty(await Com($"turmaId={Guid.NewGuid()}"));
    }

    [Theory]
    [InlineData("resultados?tamanho=101")]
    [InlineData("resultados?ordenar=turma")]
    [InlineData("resultados?situacao=Outra")]
    [InlineData("resultados?situacao=9")]
    [InlineData("resultados?unidadeId=abc")]
    [InlineData("resultados/abc")]
    [InlineData("resumo?turmaId=abc")]
    [InlineData("resumo/turmas?ordenar=nota")]
    [InlineData("resumo/turmas?pagina=0")]
    [InlineData("resumo/unidades?ordenar=participantes")]
    [InlineData("resultados.csv?unidadeId=abc")]
    [InlineData("resultados.xlsx?turmaId=abc")]
    public async Task Pedido_invalido_recebe_400(string rota)
    {
        await using var c = await CenarioAsync();

        await c.Admin.Enviar("GET", c.Rota(rota)).Json(400);
    }

    [Fact]
    public async Task Outro_cliente_nao_alcanca_nada_e_sem_cliente_ativo_e_403()
    {
        await using var c = await CorrigidoAsync();
        var deB = c.Como(M.B.Admin.Http);
        string[] rotas = [.. Leituras, $"resultados/{c.AlunoId(c.Ana)}"];

        foreach (var rota in rotas)
        {
            var resposta = await deB.Enviar("GET", c.Rota(rota)).Json(404);
            Assert.DoesNotContain("Ana Exemplo", resposta.GetRawText(), StringComparison.Ordinal);
            var semCliente = await c.Como(M.Geral).Enviar("GET", c.Rota(rota)).Json(403);
            Assert.Equal("cliente-ativo-obrigatorio", semCliente.Texto("codigo"));
            await c.Fabrica.CreateClient().Enviar("GET", c.Rota(rota)).Json(401);
        }

        await deB.Enviar("POST", c.Rota("recalcular")).Json(404);
    }

    [Fact]
    public async Task Leitor_consulta_e_nao_recalcula()
    {
        await using var c = await CorrigidoAsync();
        var leitor = c.Como(M.A1.Leitor.Http);

        foreach (var rota in Leituras)
        {
            using var resposta = await leitor.Enviar("GET", c.Rota(rota));
            Assert.Equal(200, (int)resposta.StatusCode);
        }

        await leitor.Enviar("POST", c.Rota("recalcular")).Json(403);
        // Operador também não: recalcular é de AdminCliente.
        await c.Como(M.Restrito.Http).Enviar("POST", c.Rota("recalcular")).Json(403);
    }

    [Fact]
    public async Task Restrito_a_uma_unidade_so_ve_os_proprios_alunos()
    {
        await using var c = await CorrigidoAsync();
        var restrito = c.Como(M.Restrito.Http);

        var pagina = await restrito.Enviar("GET", c.Rota("resultados")).Json(200);
        Assert.Equal(["Ana Exemplo", "Bruno Exemplo"], Nomes(pagina));
        await restrito.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Ana)}")).Json(200);
        await restrito.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Carla)}")).Json(404);
        Assert.Empty(Nomes(await restrito.Enviar("GET", c.Rota($"resultados?unidadeId={c.UnidadeId(2)}")).Json(200)));

        var resumo = await restrito.Enviar("GET", c.Rota("resumo")).Json(200);
        Assert.Equal(2, resumo.Em("participantes").GetInt32());
        // As contagens do simulado inteiro (2 em revisão, 1 alerta) são de outras unidades também.
        Assert.Equal((0, 0), (resumo.Em("pendencias.revisao").GetInt32(), resumo.Em("pendencias.alertas").GetInt32()));
        Assert.Equal(["5º ano A"], Nomes(await restrito.Enviar("GET", c.Rota("resumo/turmas")).Json(200)));
        Assert.Equal(["E.M. Monte Alegre"], Nomes(await restrito.Enviar("GET", c.Rota("resumo/unidades")).Json(200)));
        var csv = await restrito.GetStringAsync($"/api/v1{c.Rota("resultados.csv")}", Ct);
        Assert.DoesNotContain("Carla", csv, StringComparison.Ordinal);

        // Simulado só com participantes de outra unidade não existe para ele.
        c.Dados.Participantes[c.Simulado].RemoveAll(p => p.AlunoId <= c.Bruno);
        foreach (var rota in Leituras)
        {
            await restrito.Enviar("GET", c.Rota(rota)).Json(404);
        }
    }

    [Fact]
    public async Task AdminCliente_restrito_a_uma_unidade_nao_recalcula()
    {
        await using var c = await CenarioAsync();
        var conta = await M.CriarContaAsync(M.X.Admin.Http, M.A1.Dominio, new
        {
            nome = "Gestor de uma escola",
            email = $"gestor-escola-{M.Sufixo}@rede.test",
            perfil = "AdminCliente",
            vinculos = new[] { new { clienteId = M.A1.Id, unidadeId = M.A1.Unidade1 } },
        });

        var erro = await c.Como(conta.Http).Enviar("POST", c.Rota("recalcular")).Json(403);

        Assert.Equal("acesso-negado", erro.Texto("codigo"));
    }

    [Fact]
    public async Task Detalhe_traz_questoes_flags_e_nomes()
    {
        await using var c = await CorrigidoAsync();

        var bruno = await c.Admin.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Bruno)}")).Json(200);

        Assert.Equal("Bruno Exemplo", bruno.Texto("aluno.nome"));
        Assert.Equal("2019000002", bruno.Texto("aluno.matricula"));
        Assert.Equal("5º ano A", bruno.Texto("turmaNome"));
        Assert.Equal("E.M. Monte Alegre", bruno.Texto("unidadeNome"));
        Assert.Equal(7.5m, Numero(bruno, "nota"));
        Assert.EndsWith("Z", bruno.Texto("calculadoEm"), StringComparison.Ordinal);
        var questoes = bruno.GetProperty("questoes").EnumerateArray().ToList();
        Assert.Equal([1, 2, 3, 4], questoes.Select(q => q.Em("numero").GetInt32()));
        Assert.Equal(["Acerto", "Acerto", "Rasura", "Acerto"], questoes.Select(q => q.Texto("classe")));
        Assert.Equal("A", questoes[0].Texto("resposta"));
        Assert.Equal("A", questoes[0].Texto("gabarito"));
        Assert.Equal(1m, Numero(questoes[0], "pontos"));
        Assert.Null(Numero(questoes[0], "peso"));
        Assert.False(questoes[0].Em("revisada").GetBoolean());
        Assert.Equal(JsonValueKind.Null, questoes[2].Em("resposta").ValueKind);

        var carla = await c.Admin.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Carla)}")).Json(200);
        Assert.Equal("NaoCorrigido", carla.Texto("situacao"));
        Assert.Equal("ausente", carla.Texto("motivo"));
        Assert.Equal(["ausente"], carla.GetProperty("flags").EnumerateArray().Select(f => f.GetString()));
        Assert.Empty(carla.GetProperty("questoes").EnumerateArray());

        var davi = await c.Admin.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Davi)}")).Json(200);
        Assert.Equal("SemCartao", davi.Texto("situacao"));
        Assert.Equal(JsonValueKind.Null, davi.Em("cartaoId").ValueKind);
        Assert.Equal(JsonValueKind.Null, davi.Em("calculadoEm").ValueKind);
        Assert.Empty(davi.GetProperty("flags").EnumerateArray());

        await c.Admin.Enviar("GET", c.Rota($"resultados/{Guid.NewGuid()}")).Json(404);
        await c.Admin.Enviar("GET", $"/simulados/{Guid.NewGuid()}/resultados/{c.AlunoId(c.Ana)}").Json(404);
    }

    [Fact]
    public async Task Resumo_agrega_so_os_corrigidos_e_o_acerto_por_questao()
    {
        await using var c = await CorrigidoAsync();

        var resumo = await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);

        Assert.Equal(4, resumo.Em("participantes").GetInt32());
        Assert.Equal(2, resumo.Em("corrigidos").GetInt32());
        Assert.Equal(1, resumo.Em("naoCorrigidos").GetInt32());
        Assert.Equal(0, resumo.Em("pendentes").GetInt32());
        Assert.Equal(1, resumo.Em("semCartao").GetInt32());
        Assert.Equal(0, resumo.Em("erros").GetInt32());
        Assert.Equal((8.75m, 7.5m, 10m, 10m),
            (Numero(resumo, "media"), Numero(resumo, "menor"), Numero(resumo, "maior"), Numero(resumo, "notaMaxima")));
        Assert.Equal([0, 0, 0, 1, 1], resumo.GetProperty("distribuicao").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(
            [("Língua Portuguesa", 10m), ("Matemática", 7.5m)],
            resumo.GetProperty("disciplinas").EnumerateArray().Select(d => (d.Texto("disciplina"), d.Em("media").GetDecimal())));
        Assert.Equal((2, 1, 0),
            (resumo.Em("pendencias.revisao").GetInt32(), resumo.Em("pendencias.alertas").GetInt32(), resumo.Em("pendencias.erros").GetInt32()));
        Assert.False(resumo.Em("recalculando").GetBoolean());

        var terceira = resumo.GetProperty("questoes").EnumerateArray().ElementAt(2);
        Assert.Equal(3, terceira.Em("numero").GetInt32());
        Assert.Equal("Matemática", terceira.Texto("disciplina"));
        Assert.Equal("C", terceira.Texto("gabarito"));
        Assert.Equal((1, 0, 0, 1),
            (terceira.Em("acertos").GetInt32(), terceira.Em("erros").GetInt32(), terceira.Em("brancos").GetInt32(), terceira.Em("rasuras").GetInt32()));
        Assert.Equal(50m, Numero(terceira, "percentualAcerto"));
        Assert.False(terceira.Em("anulada").GetBoolean());

        var daTurmaB = await c.Admin.Enviar("GET", c.Rota($"resumo?turmaId={c.TurmaId("B")}")).Json(200);
        Assert.Equal((2, 0), (daTurmaB.Em("participantes").GetInt32(), daTurmaB.Em("corrigidos").GetInt32()));
        Assert.Null(Numero(daTurmaB, "media"));
        Assert.Null(Numero(daTurmaB.GetProperty("questoes").EnumerateArray().First(), "percentualAcerto"));
        var daUnidade1 = await c.Admin.Enviar("GET", c.Rota($"resumo?unidadeId={c.UnidadeId(1)}")).Json(200);
        Assert.Equal((2, 2), (daUnidade1.Em("participantes").GetInt32(), daUnidade1.Em("corrigidos").GetInt32()));
    }

    [Fact]
    public async Task Resumo_por_turma_e_por_unidade()
    {
        await using var c = await CorrigidoAsync();

        var turmas = await c.Admin.Enviar("GET", c.Rota("resumo/turmas?ordenar=-media")).Json(200);
        Assert.Equal(2, turmas.Em("total").GetInt32());
        var primeira = turmas.GetProperty("itens")[0];
        Assert.Equal(c.TurmaId("A").ToString(), primeira.Texto("turmaId"));
        Assert.Equal("5º ano A", primeira.Texto("nome"));
        Assert.Equal("E.M. Monte Alegre", primeira.Texto("unidadeNome"));
        Assert.Equal((2, 2), (primeira.Em("participantes").GetInt32(), primeira.Em("corrigidos").GetInt32()));
        Assert.Equal(8.75m, Numero(primeira, "media"));
        Assert.Equal(2, primeira.GetProperty("disciplinas").GetArrayLength());
        Assert.Null(Numero(turmas.GetProperty("itens")[1], "media"));
        Assert.Equal(
            ["5º ano B", "5º ano A"],
            Nomes(await c.Admin.Enviar("GET", c.Rota("resumo/turmas?ordenar=-nome")).Json(200)));
        Assert.Equal(
            ["5º ano B"],
            Nomes(await c.Admin.Enviar("GET", c.Rota($"resumo/turmas?unidadeId={c.UnidadeId(2)}")).Json(200)));
        Assert.Equal(["5º ano A"], Nomes(await c.Admin.Enviar("GET", c.Rota("resumo/turmas?busca=ano a")).Json(200)));

        var unidades = await c.Admin.Enviar("GET", c.Rota("resumo/unidades")).Json(200);
        Assert.Equal(["E.M. Monte Alegre", "E.M. Vale Verde"], Nomes(unidades));
        var monte = unidades.GetProperty("itens")[0];
        Assert.Equal(c.UnidadeId(1).ToString(), monte.Texto("unidadeId"));
        Assert.Equal(8.75m, Numero(monte, "media"));
        Assert.Equal([0, 0, 0, 1, 1], monte.GetProperty("distribuicao").EnumerateArray().Select(d => d.GetInt32()));
        Assert.Equal(["E.M. Vale Verde"], Nomes(await c.Admin.Enviar("GET", c.Rota("resumo/unidades?busca=vale")).Json(200)));
    }

    [Fact]
    public async Task Csv_tem_bom_ponto_e_virgula_virgula_decimal_e_respostas()
    {
        await using var c = await CorrigidoAsync();

        using var resposta = await c.Admin.Enviar("GET", c.Rota("resultados.csv"));

        Assert.Equal(200, (int)resposta.StatusCode);
        Assert.Equal("text/csv", resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("resultados-s7.csv", resposta.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal("no-store, private", resposta.Headers.CacheControl!.ToString());
        var bytes = await resposta.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        var linhas = Encoding.UTF8.GetString(bytes[3..]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(
            [
                "matricula;nome;unidade;turma;situacao;motivo;nota;acertos;erros;brancos;rasuras;anuladas;q01;q02;q03;q04",
                "2019000004;'=Davi Exemplo;E.M. Vale Verde;5º ano B;SemCartao;;;;;;;;;;;",
                "2019000001;Ana Exemplo;E.M. Monte Alegre;5º ano A;Corrigido;;10,00;4;0;0;0;0;A;B;C;D",
                "2019000002;Bruno Exemplo;E.M. Monte Alegre;5º ano A;Corrigido;;7,50;3;0;0;1;0;A;B;RASURA;D",
                "2019000003;Carla Exemplo;E.M. Vale Verde;5º ano B;NaoCorrigido;ausente;;;;;;;;;;",
            ],
            linhas);

        using var daTurma = await c.Admin.Enviar("GET", c.Rota($"resultados.csv?turmaId={c.TurmaId("A")}"));
        Assert.Equal("resultados-s7-t11.csv", daTurma.Content.Headers.ContentDisposition!.FileName);
        Assert.Equal(3, (await daTurma.Content.ReadAsStringAsync(Ct)).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
    }

    [Fact]
    public async Task Xlsx_abre_com_as_mesmas_colunas_e_tipos()
    {
        await using var c = await CorrigidoAsync();

        using var resposta = await c.Admin.Enviar("GET", c.Rota($"resultados.xlsx?unidadeId={c.UnidadeId(1)}"));

        Assert.Equal(200, (int)resposta.StatusCode);
        Assert.Equal(
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            resposta.Content.Headers.ContentType!.MediaType);
        Assert.Equal("resultados-s7.xlsx", resposta.Content.Headers.ContentDisposition!.FileName);
        using var pasta = new XLWorkbook(new MemoryStream(await resposta.Content.ReadAsByteArrayAsync(Ct)));
        var planilha = pasta.Worksheet("Resultados");
        Assert.Equal("matricula", planilha.Cell("A1").GetString());
        Assert.Equal("q04", planilha.Cell("P1").GetString());
        Assert.Equal(3, planilha.LastRowUsed()!.RowNumber());
        Assert.Equal("2019000001", planilha.Cell("A2").GetString());
        Assert.Equal("Ana Exemplo", planilha.Cell("B2").GetString());
        Assert.Equal("5º ano A", planilha.Cell("D2").GetString());
        Assert.Equal(XLDataType.Number, planilha.Cell("G3").DataType);
        Assert.Equal(7.5, planilha.Cell("G3").GetDouble());
        Assert.Equal(1, planilha.Cell("K3").GetDouble());
        Assert.Equal("RASURA", planilha.Cell("O3").GetString());

        // Texto que começa como fórmula continua texto.
        using var tudo = await c.Admin.Enviar("GET", c.Rota("resultados.xlsx"));
        using var completa = new XLWorkbook(new MemoryStream(await tudo.Content.ReadAsByteArrayAsync(Ct)));
        var nome = completa.Worksheet("Resultados").Cell("B2");
        Assert.False(nome.HasFormula);
        Assert.Equal("=Davi Exemplo", nome.GetString());
        Assert.True(completa.Worksheet("Resultados").Cell("G2").Value.IsBlank);
    }

    [Fact]
    public async Task Download_de_resultados_fica_auditado_sem_nome_de_aluno()
    {
        await using var c = await CorrigidoAsync();

        await c.Admin.Enviar("GET", c.Rota("resultados.csv")).Json(200);
        await c.Admin.Enviar("GET", c.Rota("resultados.xlsx")).Json(200);

        await using var escopo = c.Fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var usuario = await db.Usuarios.Where(u => u.PublicId == Guid.Parse(M.A1.Admin.Id)).Select(u => u.Id).SingleAsync(Ct);
        var eventos = await db.Auditoria
            .Where(a => a.UsuarioId == usuario && a.Tipo == "download-csv")
            .Select(a => a.Detalhe)
            .ToListAsync(Ct);
        Assert.Equal(["resultados em csv do simulado 7", "resultados em xlsx do simulado 7"], eventos.Order());
    }

    [Fact]
    public async Task Gabarito_alterado_recalcula_pelo_endpoint()
    {
        await using var c = await CorrigidoAsync();
        var rotaDoBruno = c.Rota($"resultados/{c.AlunoId(c.Bruno)}");
        var antes = await c.Admin.Enviar("GET", rotaDoBruno).Json(200);
        c.Gabarito("ABCD", 3);

        using var aceito = await c.Admin.Enviar("POST", c.Rota("recalcular"));
        Assert.Equal(202, (int)aceito.StatusCode);
        using var corpo = JsonDocument.Parse(await aceito.Content.ReadAsStringAsync(Ct));
        var job = corpo.RootElement.GetProperty("jobId").GetGuid();
        Assert.Equal($"/api/v1/jobs/{job}", aceito.Headers.Location!.OriginalString);
        var feito = await c.EsperarAsync(job);

        Assert.Equal("CorrigirSimulado", feito.Texto("tipo"));
        Assert.Equal(c.SimuladoId.ToString(), feito.Texto("referencia.id"));
        Assert.Equal((3, 0), (feito.Em("total").GetInt32(), feito.Em("falhas").GetInt32()));
        var depois = await c.Admin.Enviar("GET", rotaDoBruno).Json(200);
        Assert.Equal(10m, Numero(depois, "nota"));
        Assert.Equal(1, depois.Em("anuladas").GetInt32());
        Assert.NotEqual(antes.Texto("calculadoEm"), depois.Texto("calculadoEm"));
        var resumo = await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);
        Assert.False(resumo.Em("recalculando").GetBoolean());
        var terceira = resumo.GetProperty("questoes").EnumerateArray().ElementAt(2);
        Assert.True(terceira.Em("anulada").GetBoolean());
        Assert.Equal(100m, Numero(terceira, "percentualAcerto"));
    }

    [Fact]
    public async Task Recalcular_duas_vezes_nao_duplica_linhas()
    {
        await using var c = await CorrigidoAsync();
        await c.CorrigirAsync();
        await c.CorrigirAsync(c.Ana);

        await using var escopo = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.Equal(3, await db.Set<Resultado>().CountAsync(Ct));
        Assert.Equal(8, await db.Set<ResultadoQuestao>().CountAsync(Ct));
        Assert.Equal(4, await db.Set<ResultadoDisciplina>().CountAsync(Ct));
    }

    [Fact]
    public async Task Correcao_de_um_aluno_mexe_so_no_dele_e_cartao_descartado_apaga()
    {
        await using var c = await CorrigidoAsync();
        c.DarCartao(c.Ana, "DCBA");
        c.DarCartao(c.Bruno, "DCBA");

        await c.CorrigirAsync(c.Ana);

        async Task<JsonElement> Aluno(long id)
            => await c.Admin.Enviar("GET", c.Rota($"resultados/{c.AlunoId(id)}")).Json(200);
        Assert.Equal(0m, Numero(await Aluno(c.Ana), "nota"));
        Assert.Equal(7.5m, Numero(await Aluno(c.Bruno), "nota"));

        c.Dados.Cartoes[c.Simulado].RemoveAll(x => x.AlunoId == c.Ana);
        await c.CorrigirAsync(c.Ana);

        Assert.Equal("SemCartao", (await Aluno(c.Ana)).Texto("situacao"));
        Assert.Equal("Corrigido", (await Aluno(c.Bruno)).Texto("situacao"));
    }

    [Fact]
    public async Task Cartao_duvidoso_fica_fora_ate_ser_revisado_e_divergencia_vira_erro()
    {
        await using var c = await CenarioAsync();
        c.DarCartao(c.Ana, "AB?D", EstadoCartao.RequerRevisao);
        c.DarCartao(c.Bruno, "ABC");
        await c.CorrigirAsync();

        var resumo = await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);
        Assert.Equal((0, 1, 1), (resumo.Em("corrigidos").GetInt32(), resumo.Em("pendentes").GetInt32(), resumo.Em("erros").GetInt32()));
        Assert.Null(Numero(resumo, "media"));
        var bruno = await c.Admin.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Bruno)}")).Json(200);
        Assert.Equal(("Erro", "gabaritoDivergente"), (bruno.Texto("situacao"), bruno.Texto("motivo")));
        Assert.Null(Numero(bruno, "nota"));

        c.DarCartao(c.Ana, "ABCD", EstadoCartao.Revisado);
        await c.CorrigirAsync(c.Ana);

        var depois = await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);
        Assert.Equal((1, 0), (depois.Em("corrigidos").GetInt32(), depois.Em("pendentes").GetInt32()));
        Assert.Equal(10m, Numero(depois, "media"));
    }

    [Fact]
    public async Task Rascunho_nao_tem_resultados_nem_recalculo()
    {
        await using var c = await CorrigidoAsync();
        c.Situacao(SituacaoSimulado.Rascunho);

        var pagina = await c.Admin.Enviar("GET", c.Rota("resultados")).Json(200);
        Assert.Equal(0, pagina.Em("total").GetInt32());
        var resumo = await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);
        Assert.Equal(0, resumo.Em("participantes").GetInt32());
        SemGabarito(resumo);
        await c.Admin.Enviar("GET", c.Rota($"resultados/{c.AlunoId(c.Ana)}")).Json(404);
        var erro = await c.Admin.Enviar("POST", c.Rota("recalcular")).Json(409);
        Assert.Equal("estado-invalido", erro.Texto("codigo"));
        await c.Admin.Enviar("POST", "/simulados/abc/recalcular").Json(400);
    }

    [Theory]
    [InlineData(SituacaoSimulado.Rascunho)]
    [InlineData(SituacaoSimulado.EmAplicacao)]
    public async Task Sem_participantes_o_resumo_nao_traz_o_gabarito(SituacaoSimulado situacao)
    {
        await using var c = await CenarioAsync();
        c.Situacao(situacao);
        c.SemParticipantes(turmaNaUnidade1: true);

        foreach (var http in new[] { c.Admin, c.Como(M.Restrito.Http) })
        {
            var resumo = await http.Enviar("GET", c.Rota("resumo")).Json(200);
            Assert.Equal(0, resumo.Em("participantes").GetInt32());
            SemGabarito(resumo);
        }
    }

    [Theory]
    [InlineData(SituacaoSimulado.Rascunho)]
    [InlineData(SituacaoSimulado.EmAplicacao)]
    public async Task Restrito_sem_turma_no_simulado_recebe_404_mesmo_sem_participantes(SituacaoSimulado situacao)
    {
        await using var c = await CenarioAsync();
        c.Situacao(situacao);
        c.SemParticipantes(turmaNaUnidade1: false);

        foreach (var rota in Leituras)
        {
            await c.Como(M.Restrito.Http).Enviar("GET", c.Rota(rota)).Json(404);
        }

        await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);
    }

    private static void SemGabarito(JsonElement resumo)
    {
        Assert.Equal(JsonValueKind.Null, resumo.Em("notaMaxima").ValueKind);
        Assert.Empty(resumo.GetProperty("questoes").EnumerateArray());
    }

    [Fact]
    public async Task Job_que_desiste_aparece_no_job_e_nao_deixa_o_simulado_recalculando()
    {
        await using var c = await CenarioAsync();
        c.Dados.Provas.Clear();

        var job = await c.SolicitarAsync();
        var falhou = await c.EsperarAsync(job, "Falhou");

        Assert.Equal("O simulado não tem prova.", falhou.Texto("erro"));
        var resumo = await c.Admin.Enviar("GET", c.Rota("resumo")).Json(200);
        Assert.False(resumo.Em("recalculando").GetBoolean());
        Assert.Equal(JsonValueKind.Null, resumo.Em("notaMaxima").ValueKind);
        Assert.Empty(resumo.GetProperty("questoes").EnumerateArray());
    }
}
