using OmrEngine.Layouts;
using SistemaCorrecao.Testes.Integracao.Templates.Desenho.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Do desenho à leitura, sem portas falsas: o cartão criado no sistema é impresso, preenchido e lido (US1.6).</summary>
public sealed class DesenhoDePontaAPontaTestes(ApiFixture api) : TesteDeDesenho(api)
{
    private const string Matricula = "2027009001";

    /// <summary>
    /// Com os adornos de um cartão completo e só com a moldura e a linha do desenho novo do editor, que precisam bastar
    /// para o alinhamento (sem elas, este mesmo cartão é lido deslocado).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cartao_desenhado_e_publicado_e_lido_sem_divergencia(bool soComAEstruturaDoDesenhoNovo)
    {
        var desenho = soComAEstruturaDoDesenhoNovo
            ? Desenhos.Documento([
                Desenhos.QrDoDesenhoNovo(), .. Desenhos.Campos(), Desenhos.Grade(), Desenhos.Flags(),
                .. Desenhos.EstruturaDoDesenhoNovo()])
            : Desenhos.Padrao(Desenhos.Adornos());
        await using var fabrica = Api.CriarFabrica(new()
        {
            ["Jobs:Servidor"] = "true", ["Jobs:Fila"] = $"ponta-{Guid.NewGuid():N}",
        });
        var gestor = fabrica.Como(M.A1.Admin.Http);

        // Desenhar, gerar, publicar e ativar.
        var template = await CriarDesenhadoAsync(gestor);
        await SalvarAsync(gestor, template, 0, desenho);
        await RenderizarAsync(gestor, template, 1);
        var versao = await gestor.Enviar("GET", $"/templates/{template}/layouts/1").Json(200);
        Assert.Empty(versao.Em("avisos").EnumerateArray());
        await gestor.Enviar("POST", $"/templates/{template}/layouts/1/publicar").Json(200);
        await gestor.Enviar("POST", $"/templates/{template}/ativar").Json(200);

        // Turma, aluno e prova.
        var turma = (await gestor.Enviar("POST", "/turmas", new
        {
            unidadeId = M.A1.Unidade1, anoLetivo = 2027, serie = "5º ano", nome = "A", turno = "Matutino",
        }).Json(201)).Texto("id");
        await gestor.Enviar("POST", "/alunos", new { matricula = Matricula, nome = "Aluno Sintético", turmaId = turma })
            .Json(201);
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
        var layout = TemplateLayoutJson.Desserializar(await File.ReadAllTextAsync(
            Path.Combine(
                Api.PastaDeArquivos, "clientes", M.A1.Id, "templates", template, "layouts", "v1", "layout.json"),
            Ct));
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
        Assert.Equal(Matricula, cartao.Texto("aluno.matricula"));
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

    /// <summary>US4: o desenho convertido de um layout da carga inicial publica sem edição.</summary>
    [Fact]
    public async Task Template_da_carga_inicial_importado_publica_sem_edicao()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(await M.AdminEmpresaEmAsync(M.X, M.A1.Id));
        await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "semed-manaus" }).Json(200);
        var origem = (await http.Enviar("GET", "/templates?tamanho=100").Json(200)).Em("itens").EnumerateArray()
            .Single(t => t.Em("codigoQr").GetInt32() == 32).Texto("id");
        var id = (await http.Enviar("POST", "/templates", new
        {
            tipo = "Prova", codigoQr = 90, nome = "Importado", qtdQuestoes = Embutido.Questoes.Count,
            qtdAlternativas = 4, origemMaster = "Desenho", qtdFlags = Embutido.Flags.Count,
            qtdCodigoDeficiencia = Embutido.CodigoDeficiencia.Count,
        }).Json(201)).Texto("id");

        var importado = await http
            .Enviar("POST", $"/templates/{id}/desenho/importar-de/{origem}", new { revisao = 0 }).Json(200);
        Assert.Empty(importado.Em("problemas").EnumerateArray());
        await RenderizarAsync(http, id, 1);

        var versao = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.DoesNotContain("alinhamento-fraco", Codigos(versao, "avisos"));
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
    }

    private static async Task ConcluirAsync(HttpClient http, string jobId)
    {
        var job = await AteTerminarAsync(http, jobId);
        Assert.True(job.Texto("estado") == "Concluido", job.GetRawText());
    }
}
