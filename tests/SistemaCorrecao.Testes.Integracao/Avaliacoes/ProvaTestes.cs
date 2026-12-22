using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

public sealed class ProvaTestes(ApiFixture api) : TesteDeApi(api)
{
    private static string[] Campos(JsonElement problema)
        => [.. problema.Em("errors").EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal)];

    [Fact]
    public async Task Salva_e_obtem_a_prova()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarSimuladoAsync();
        await c.Operador.Enviar("GET", $"/simulados/{id}/prova").Json(404);

        var salva = await c.Operador.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito(peso: 2.5m, letras: "abCD ")).Json(200);
        Assert.Equal(c.Template.PublicId.ToString(), salva.Texto("templateId"));
        Assert.Equal(c.Template.Nome, salva.Texto("templateNome"));
        Assert.Equal(12.5m, salva.Em("pesoTotal").GetDecimal());
        Assert.Equal(JsonValueKind.Null, salva.Em("layoutVersaoId").ValueKind);
        Assert.Equal("A", salva.Em("questoes")[0].Texto("gabarito"));
        Assert.Equal("D09", salva.Em("questoes")[0].Texto("assunto"));
        Assert.Equal(JsonValueKind.Null, salva.Em("questoes")[4].Em("gabarito").ValueKind);

        // Substituir sem peso limpa o total e atualiza as letras.
        await c.Operador.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito(letras: "DCBAD")).Json(200);
        var lida = await c.Operador.Enviar("GET", $"/simulados/{id}/prova").Json(200);
        Assert.Equal(JsonValueKind.Null, lida.Em("pesoTotal").ValueKind);
        Assert.Equal("D", lida.Em("questoes")[0].Texto("gabarito"));

        var detalhe = await c.Gestor.Enviar("GET", $"/simulados/{id}").Json(200);
        Assert.True(detalhe.Em("temProva").GetBoolean());
        Assert.True(detalhe.Em("gabaritoCompleto").GetBoolean());
        var lista = await c.Gestor.Enviar("GET", "/simulados").Json(200);
        Assert.Equal(5, lista.Em("itens")[0].Em("qtdQuestoes").GetInt32());
    }

    [Fact]
    public async Task Gabarito_invalido_aponta_a_linha_pelo_indice()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarSimuladoAsync();
        var rota = $"/simulados/{id}/prova";

        var letra = await c.Operador.Enviar("PUT", rota, c.Gabarito(letras: "ABCDE")).Json(400);
        Assert.Equal("validacao", letra.Texto("codigo"));
        Assert.Equal(["questoes[4].gabarito"], Campos(letra));
        Assert.Equal("\"E\" é inválida: a prova tem 4 respostas.", letra.Em("errors").GetProperty("questoes[4].gabarito")[0].GetString());

        var linhas = await c.Operador.Enviar("PUT", rota, new
        {
            templateId = c.Template.PublicId,
            qtdAlternativas = 4,
            qtdQuestoes = 5,
            questoes = new object[]
            {
                new { numero = 1, gabarito = "A", disciplina = "", peso = 1 },
                new { numero = 1, gabarito = "A", disciplina = "Arte", peso = 101 },
                new { numero = 3, gabarito = "A", disciplina = "Arte", assunto = new string('x', 151), peso = 1 },
                new { numero = 4, gabarito = "A", disciplina = "Arte" },
                new { numero = 6, gabarito = "A", disciplina = "Arte", peso = 1 },
            },
        }).Json(400);
        Assert.Equal(
            ["questoes[0].disciplina", "questoes[1].numero", "questoes[1].peso", "questoes[2].assunto", "questoes[3].peso", "questoes[4].numero"],
            Campos(linhas));

        Assert.Equal(["qtdAlternativas", "qtdQuestoes", "questoes", "templateId"], Campos(await c.Operador.Enviar("PUT", rota, new { }).Json(400)));

        foreach (var template in new[]
        {
            c.NovoTemplate(situacao: SituacaoTemplate.Rascunho).PublicId,
            c.NovoTemplate(TipoTemplate.Qse).PublicId,
            Guid.NewGuid(),
        })
        {
            Assert.Equal(["templateId"], Campos(await c.Operador.Enviar("PUT", rota, c.Gabarito(template)).Json(400)));
        }

        var incompativel = await c.Operador.Enviar("PUT", rota, c.Gabarito(c.NovoTemplate(alternativas: 5).PublicId)).Json(400);
        Assert.Equal(["qtdAlternativas"], Campos(incompativel));
        await c.Operador.Enviar("GET", "/simulados/abc/prova").Json(400);
    }

    [Fact]
    public async Task Prova_so_muda_em_rascunho_e_trocar_o_template_limpa_o_layout()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarComProvaAsync();
        await c.TransicionarAsync(id, "EmAplicacao");

        var fora = await c.Operador.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito()).Json(409);

        Assert.Equal("estado-invalido", fora.Texto("codigo"));
    }

    [Fact]
    public async Task Patch_em_rascunho_muda_so_o_campo_enviado()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarComProvaAsync();
        var rota = $"/simulados/{id}/prova/questoes/1";

        var alterada = await c.Gestor.Enviar("PATCH", rota, new { gabarito = "c" }).Json(200);
        Assert.Equal("C", alterada.Texto("questao.gabarito"));
        Assert.Equal("D09", alterada.Texto("questao.assunto"));
        Assert.Equal(JsonValueKind.Null, alterada.Em("jobId").ValueKind);

        var semAssunto = await c.Gestor.Enviar("PATCH", rota, new { assunto = (string?)null, gabarito = (string?)null }).Json(200);
        Assert.Equal(JsonValueKind.Null, semAssunto.Em("questao.assunto").ValueKind);
        Assert.Equal(JsonValueKind.Null, semAssunto.Em("questao.gabarito").ValueKind);

        // Em rascunho sem motivo não há histórico.
        var historico = await c.Gestor.Enviar("GET", $"/simulados/{id}/prova/historico").Json(200);
        Assert.Equal(0, historico.Em("total").GetInt32());

        Assert.Equal(["peso"], Campos(await c.Gestor.Enviar("PATCH", rota, new { peso = 2 }).Json(400)));
        await c.Gestor.Enviar("PATCH", $"/simulados/{id}/prova/questoes/6", new { anulada = true }).Json(404);
        await c.Gestor.Enviar("PATCH", $"/simulados/{await c.CriarSimuladoAsync("Sem prova")}/prova/questoes/1", new { anulada = true }).Json(404);
    }

    [Fact]
    public async Task Patch_em_aplicacao_exige_motivo_registra_historico_e_recalcula()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarSimuladoAsync();
        await c.Operador.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito(peso: 2m)).Json(200);
        await c.TransicionarAsync(id, "EmAplicacao");
        var rota = $"/simulados/{id}/prova/questoes/2";

        Assert.Equal(["motivo"], Campos(await c.Gestor.Enviar("PATCH", rota, new { gabarito = "C" }).Json(400)));
        Assert.Equal(["motivo"], Campos(await c.Gestor.Enviar("PATCH", rota, new { gabarito = "C", motivo = "x" }).Json(400)));
        Assert.Equal(["gabarito"], Campos(await c.Gestor.Enviar("PATCH", rota, new { gabarito = "E", motivo = "Errado." }).Json(400)));
        Assert.Equal(["gabarito"], Campos(await c.Gestor.Enviar("PATCH", rota, new { gabarito = (string?)null, motivo = "Errado." }).Json(400)));
        Assert.Equal(["peso"], Campos(await c.Gestor.Enviar("PATCH", rota, new { peso = (decimal?)null, motivo = "Errado." }).Json(400)));
        Assert.Equal(["disciplina"], Campos(await c.Gestor.Enviar("PATCH", rota, new { disciplina = "", motivo = "Errado." }).Json(400)));

        // Sem cartão lido: 200, nada a recalcular.
        var semCartoes = await c.Gestor.Enviar("PATCH", rota, new { gabarito = "C", motivo = "Gabarito digitado errado." }).Json(200);
        Assert.Equal(JsonValueKind.Null, semCartoes.Em("jobId").ValueKind);
        Assert.Empty(c.Fonte.Correcoes);

        var interno = await c.IdInternoAsync(id);
        c.Fonte.CartoesLidos[interno] = 4;
        using var resposta = await c.Gestor.Enviar("PATCH", rota, new { anulada = true, peso = 3.5m, motivo = "Questão anulada." });
        Assert.Equal(202, (int)resposta.StatusCode);
        var job = Assert.Single(c.Fonte.Correcoes);
        Assert.Equal((interno, (long?)null), (job.Simulado, job.Aluno));
        Assert.Equal($"/api/v1/jobs/{job.Job}", resposta.Headers.Location!.OriginalString);
        var corpo = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement;
        Assert.Equal(job.Job, corpo.Em("jobId").GetGuid());
        Assert.True(corpo.Em("questao.anulada").GetBoolean());

        // Repetir o mesmo pedido não muda nada: nem histórico nem recálculo.
        await c.Gestor.Enviar("PATCH", rota, new { anulada = true, motivo = "De novo." }).Json(200);
        Assert.Single(c.Fonte.Correcoes);

        var historico = await c.Gestor.Enviar("GET", $"/simulados/{id}/prova/historico?tamanho=2").Json(200);
        Assert.Equal(3, historico.Em("total").GetInt32());
        var todos = await c.Gestor.Enviar("GET", $"/simulados/{id}/prova/historico").Json(200);
        var itens = todos.Em("itens").EnumerateArray().ToList();
        Assert.Equal(["Anulada", "Peso", "Gabarito"], itens.Select(i => i.Texto("campo")));
        Assert.Equal(("2", "3.5"), (itens[1].Texto("valorAnterior"), itens[1].Texto("valorNovo")));
        Assert.Equal(("B", "C"), (itens[2].Texto("valorAnterior"), itens[2].Texto("valorNovo")));
        Assert.Equal("Gabarito digitado errado.", itens[2].Texto("motivo"));
        Assert.Equal("Gestor a1", itens[2].Texto("usuarioNome"));
        Assert.Equal(2, itens[2].Em("numero").GetInt32());

        await c.TransicionarAsync(id, "Encerrado");
        await c.Gestor.Enviar("PATCH", rota, new { anulada = false, motivo = "Depois." }).Json(409);
        await c.Gestor.Enviar("GET", $"/simulados/{id}/prova/historico?ordenar=nome").Json(400);
    }

    [Fact]
    public async Task Perfil_insuficiente_responde_403()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarComProvaAsync();

        await c.Leitor.Enviar("GET", $"/simulados/{id}/prova").Json(403);
        await c.Leitor.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito()).Json(403);
        await c.Operador.Enviar("PATCH", $"/simulados/{id}/prova/questoes/1", new { anulada = true }).Json(403);
        await c.Operador.Enviar("GET", $"/simulados/{id}/prova/historico").Json(403);
        await c.Restrito.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito()).Json(403);
        await c.Restrito.Enviar("GET", $"/simulados/{id}/prova").Json(200);
    }
}
