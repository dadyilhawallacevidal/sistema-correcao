using OmrEngine.Layouts;
using SistemaCorrecao.Testes.Integracao.Templates.Desenho.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Da prova à leitura, para os testes que terminam com um cartão preenchido.</summary>
public abstract class TesteDePontaAPonta(ApiFixture api) : TesteDeDesenho(api)
{
    /// <summary>
    /// Monta turma, aluno e prova de 20 questões sobre o template (já ativo), imprime o cartão, preenche-o pela
    /// geometria publicada em <paramref name="versao"/> e confere a leitura: toda resposta e toda flag.
    /// </summary>
    protected async Task LerCartaoPreenchidoAsync(HttpClient gestor, string template, int versao, string matricula)
    {
        var turma = (await gestor.Enviar("POST", "/turmas", new
        {
            unidadeId = M.A1.Unidade1, anoLetivo = 2027, serie = "5º ano", nome = "A", turno = "Matutino",
        }).Json(201)).Texto("id");
        await gestor.Enviar("POST", "/alunos", new { matricula, nome = "Aluno Sintético", turmaId = turma }).Json(201);
        var simulado = (await gestor.Enviar("POST", "/simulados", new
        {
            nome = "Diagnóstica", anoLetivo = 2027, periodoInicio = "2027-03-09", periodoFim = "2027-03-13",
            turmaIds = new[] { turma },
        }).Json(201)).Texto("id");
        await gestor.Enviar("PUT", $"/simulados/{simulado}/prova", new
        {
            templateId = template,
            qtdAlternativas = 4,
            qtdQuestoes = 20,
            questoes = Enumerable.Range(1, 20)
                .Select(n => new { numero = n, gabarito = "A", disciplina = "Matemática", anulada = false })
                .ToArray(),
        }).Json(200);
        await gestor.Enviar("POST", $"/simulados/{simulado}/transicoes", new { para = "EmAplicacao" }).Json(200);

        // Imprimir o cartão e preenchê-lo pela geometria publicada.
        var geracao = await gestor
            .Enviar("POST", $"/simulados/{simulado}/documentos", new { tipo = "Cartoes", turmaIds = new[] { turma } })
            .Json(202);
        await ConcluirAsync(gestor, geracao.Texto("jobId"));
        var documento = (await gestor.Enviar("GET", $"/simulados/{simulado}/documentos").Json(200))[0].Texto("id");
        using var download = await gestor.Enviar("GET", $"/documentos/{documento}/conteudo");
        Assert.Equal(200, (int)download.StatusCode);
        var impresso = await download.Content.ReadAsByteArrayAsync(Ct);
        var layout = await LayoutDaVersaoAsync(template, versao);
        var marcas = new Dictionary<int, string> { [1] = "A", [2] = "B", [5] = "AC", [11] = "D", [20] = "C" };
        var preenchido = CartaoGeradoSintetico.Preencher(impresso, layout, marcas, "deficiente");

        // Ler.
        var formulario = new MultipartFormDataContent();
        var arquivo = new ByteArrayContent(preenchido);
        arquivo.Headers.ContentType = new("application/pdf");
        formulario.Add(arquivo, "arquivos", "turma.pdf");
        formulario.Add(new StringContent(simulado), "simuladoId");
        var enviado = await gestor.Enviar("POST", "/lotes", formulario).Json(202);
        await ConcluirAsync(gestor, enviado.Texto("jobId"));

        var lote = await gestor.Enviar("GET", $"/lotes/{enviado.Texto("id")}").Json(200);
        Assert.Equal(1, lote.Em("contadores.lido").GetInt32());
        var item = (await gestor.Enviar("GET", $"/cartoes?loteId={enviado.Texto("id")}").Json(200)).Em("itens")[0];
        var cartao = await gestor.Enviar("GET", $"/cartoes/{item.Texto("id")}").Json(200);
        Assert.Equal("Lido", cartao.Texto("estado"));
        Assert.True(cartao.Em("qrLido").GetBoolean());
        Assert.Equal(matricula, cartao.Texto("aluno.matricula"));
        Assert.Equal(JsonValueKind.Null, cartao.Em("alerta").ValueKind);
        var questoes = cartao.Em("questoes").EnumerateArray().ToList();
        Assert.Equal(20, questoes.Count);
        foreach (var questao in questoes)
        {
            var esperado = marcas.GetValueOrDefault(questao.Em("numero").GetInt32()) switch
            {
                null => ("Branco", null),
                { Length: 1 } letra => ("Letra", letra),
                _ => ("Multipla", (string?)null),
            };
            Assert.Equal(esperado, (questao.Texto("resposta"), questao.Em("letra").GetString()));
        }

        Assert.Equal(
            [("abandono", false), ("ausente", false), ("deficiente", true), ("transferido", false)],
            cartao.Em("flags").EnumerateArray()
                .Select(f => (f.Texto("nome"), f.Em("marcada").GetBoolean()))
                .OrderBy(f => f.Item1, StringComparer.Ordinal));
    }

    protected async Task<OmrEngine.Contracts.TemplateLayout> LayoutDaVersaoAsync(string template, int versao)
        => TemplateLayoutJson.Desserializar(await File.ReadAllTextAsync(
            Path.Combine(
                Api.PastaDeArquivos, "clientes", M.A1.Id, "templates", template, "layouts", $"v{versao}",
                "layout.json"),
            Ct));

    protected static async Task ConcluirAsync(HttpClient http, string jobId)
    {
        var job = await AteTerminarAsync(http, jobId);
        Assert.True(job.Texto("estado") == "Concluido", job.GetRawText());
    }
}
