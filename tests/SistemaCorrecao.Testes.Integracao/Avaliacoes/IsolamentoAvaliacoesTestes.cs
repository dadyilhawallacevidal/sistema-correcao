using SistemaCorrecao.Avaliacoes.Contracts;

using Microsoft.Extensions.DependencyInjection;

namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

public sealed class RotasAvaliacoes : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas =>
    [
        "GET simulados", "GET simulados/{id}", "POST simulados", "PUT simulados/{id}", "DELETE simulados/{id}",
        "POST simulados/{id}/transicoes", "GET simulados/{id}/prova", "PUT simulados/{id}/prova",
        "PATCH simulados/{id}/prova/questoes/{numero}", "GET simulados/{id}/prova/historico",
        "POST simulados/{id}/documentos", "GET simulados/{id}/documentos", "GET documentos/{id}/conteudo",
        "GET simulados/{id}/documentos/zip",
    ];
}

public sealed class IsolamentoAvaliacoesTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Outro_cliente_recebe_404_e_nada_vaza_nem_muda()
    {
        await using var c = await Cenario.CriarAsync(Api, M, comJobs: true);
        var id = await c.CriarComProvaAsync("Nome que nao pode vazar");
        await c.Gestor.Enviar("POST", $"/simulados/{id}/documentos", new { tipo = "ListaPresenca" }).Json(202);
        var documento = await PrimeiroDocumentoAsync(c, id);
        var antes = (await c.Gestor.Enviar("GET", $"/simulados/{id}").Json(200)).GetRawText();
        var b = c.GestorDeB;

        await b.Enviar("GET", $"/simulados/{id}").Json(404);
        await b.Enviar("PUT", $"/simulados/{id}", c.NovoSimulado("Invadido")).Json(404);
        await b.Enviar("DELETE", $"/simulados/{id}").Json(404);
        await b.Enviar("POST", $"/simulados/{id}/transicoes", new { para = "EmAplicacao" }).Json(404);
        await b.Enviar("GET", $"/simulados/{id}/prova").Json(404);
        await b.Enviar("PUT", $"/simulados/{id}/prova", c.Gabarito()).Json(404);
        await b.Enviar("PATCH", $"/simulados/{id}/prova/questoes/1", new { anulada = true }).Json(404);
        await b.Enviar("GET", $"/simulados/{id}/prova/historico").Json(404);
        await b.Enviar("POST", $"/simulados/{id}/documentos", new { tipo = "ListaPresenca" }).Json(404);
        await b.Enviar("GET", $"/simulados/{id}/documentos").Json(404);
        await b.Enviar("GET", $"/documentos/{documento}/conteudo").Json(404);
        await b.Enviar("GET", $"/simulados/{id}/documentos/zip").Json(404);
        // Turmas de A1 não existem para B, e a listagem de B não mostra nada de A1.
        await b.Enviar("POST", "/simulados", c.NovoSimulado("Plantado")).Json(400);
        Assert.Empty((await b.Enviar("GET", "/simulados?tamanho=100").Json(200)).Ids());

        Assert.Equal(antes, (await c.Gestor.Enviar("GET", $"/simulados/{id}").Json(200)).GetRawText());
    }

    [Fact]
    public async Task As_portas_servem_so_o_cliente_ativo_e_a_escrita_e_idempotente()
    {
        await using var c = await Cenario.CriarAsync(Api, M);
        var id = await c.CriarComProvaAsync();
        var interno = await c.IdInternoAsync(id);
        var ct = TestContext.Current.CancellationToken;

        await using var deA1 = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var consulta = deA1.ServiceProvider.GetRequiredService<IConsultaAvaliacoes>();
        var simulado = await consulta.SimuladoAsync(Guid.Parse(id), ct);
        Assert.Equal((interno, 1, true), (simulado!.Id, simulado.Codigo, simulado.Ativo));
        Assert.Equal(new[] { c.TurmaA.UnidadeId, c.TurmaB.UnidadeId }.Order(), simulado.UnidadeIds.Order());
        Assert.Equivalent(simulado, await consulta.SimuladoPorCodigoAsync(1, ct), strict: true);
        Assert.Equivalent(simulado, Assert.Single(await consulta.SimuladosPorIdAsync([interno, 999_999], ct)), strict: true);
        var prova = await consulta.ProvaAsync(interno, ct);
        Assert.Equal((c.Template.Id, 5, 4, null), (prova!.TemplateId, prova.QtdQuestoes, prova.QtdAlternativas, prova.LayoutId));
        Assert.Equal([1, 2, 3, 4, 5], prova.Questoes.Select(q => q.Numero));
        Assert.True(await consulta.TemplateEmUsoAsync(c.Template.Id, ct));
        Assert.False(await consulta.TemplateEmUsoAsync(c.NovoTemplate().Id, ct));

        var participacao = deA1.ServiceProvider.GetRequiredService<IParticipacaoAvaliacoes>();
        var primeiro = c.NovoTemplate().LayoutPublicadoId!.Value;
        var segundo = c.NovoTemplate().LayoutPublicadoId!.Value;
        Assert.Equal(primeiro, await participacao.FixarLayoutAsync(interno, primeiro, ct));
        Assert.Equal(primeiro, await participacao.FixarLayoutAsync(interno, segundo, ct));
        var turma = c.TurmaA;
        var aluno = c.NovoAluno(turma, "Fábio Exemplo", "2027123").Id;

        // Leituras paralelas do mesmo aluno: um participante só.
        var paralelas = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            await using var escopo = await c.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
            return await escopo.ServiceProvider.GetRequiredService<IParticipacaoAvaliacoes>()
                .GarantirParticipanteAsync(interno, aluno, turma.Id, turma.UnidadeId, ct);
        }));
        Assert.All(paralelas, p => Assert.Equal(new ParticipanteRef(aluno, turma.Id, turma.UnidadeId), p));
        Assert.Single(await consulta.ParticipantesAsync(interno, ct));

        await using var deB = await c.Fabrica.EscopoDoClienteAsync(M.B.Admin, M.B);
        var alheia = deB.ServiceProvider.GetRequiredService<IConsultaAvaliacoes>();
        Assert.Null(await alheia.SimuladoAsync(Guid.Parse(id), ct));
        Assert.Null(await alheia.ProvaAsync(interno, ct));
        Assert.Empty(await alheia.ParticipantesAsync(interno, ct));
        Assert.False(await alheia.TemplateEmUsoAsync(c.Template.Id, ct));
        await Assert.ThrowsAnyAsync<Exception>(() => deB.ServiceProvider.GetRequiredService<IParticipacaoAvaliacoes>()
            .FixarLayoutAsync(interno, segundo, ct));
    }

    private static async Task<string> PrimeiroDocumentoAsync(Cenario c, string id)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var documentos = await c.Gestor.Enviar("GET", $"/simulados/{id}/documentos").Json(200);
            if (documentos.GetArrayLength() > 0)
            {
                return documentos[0].Texto("id");
            }

            Assert.True(DateTime.UtcNow < limite, "A lista de presença não foi gerada.");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }
}
