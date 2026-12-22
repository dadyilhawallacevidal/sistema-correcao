using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class RevisaoTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Cartao_que_nasce_em_revisao_pede_a_correcao_do_aluno()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);

        var (_, cartoes) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana), Meias: new Dictionary<int, char> { [5] = 'B' }));

        Assert.Equal("RequerRevisao", (await cenario.CartaoAsync(cartoes[0])).Texto("estado"));
        Assert.Equal(
            (cenario.Portas.Simulados[0].Id, (long?)cenario.Portas.Alunos[0].Id), Assert.Single(cenario.Portas.Correcoes));
    }

    [Fact]
    public async Task Fila_decisao_quadro_e_confirmacao()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (lote, cartoes) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana)),
            new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13), Meias: new Dictionary<int, char> { [5] = 'B' }));
        var (lido, duvidoso) = (cartoes[0], cartoes[1]);
        var rota = $"/cartoes/{duvidoso}";
        cenario.Portas.Correcoes.Clear();

        var proximo = await cenario.Operador.Enviar("GET", $"/revisao/proximo?loteId={lote}").Json(200);
        Assert.Equal((duvidoso, 1), (proximo.Texto("cartaoId"), proximo.GetProperty("restantes").GetInt32()));
        var numero = proximo.GetProperty("numero").GetInt64();
        await cenario.Operador.Enviar("GET", $"/revisao/proximo?depoisDe={numero}").Json(204);
        await cenario.Operador.Enviar("GET", $"/revisao/proximo?turmaId={cenario.Portas.Turmas[0].PublicId}").Json(204);
        await cenario.Restrito.Enviar("GET", "/revisao/proximo").Json(204);
        await cenario.OutroCliente.Enviar("GET", "/revisao/proximo").Json(204);
        await cenario.Leitor.Enviar("GET", "/revisao/proximo").Json(403);
        await cenario.Operador.Enviar("GET", "/revisao/proximo?depoisDe=x").Json(400);

        var detalhe = await cenario.CartaoAsync(duvidoso);
        Assert.Equal("RequerRevisao", detalhe.Texto("estado"));
        var questao = detalhe.GetProperty("questoes")[4];
        Assert.Equal("Duvidosa", questao.Texto("classificacao"));
        Assert.True(questao.GetProperty("pendente").GetBoolean());
        Assert.Equal("B", questao.Texto("sugestao.letra"));
        var versao = detalhe.GetProperty("versao").GetInt32();

        var pendencias = await cenario.Operador.Enviar("POST", $"{rota}/confirmar", new { versao }).Json(409);
        Assert.EndsWith("pendencias", pendencias.Texto("type"), StringComparison.Ordinal);

        var decisao = $"{rota}/questoes/5/decisao";
        await cenario.Operador.Enviar("PUT", decisao, new { versao }).Json(400);
        await cenario.Operador.Enviar("PUT", decisao, new { acao = "Corrigir", versao }).Json(400);
        await cenario.Operador.Enviar("PUT", decisao, new { acao = "Corrigir", letra = "Z", versao }).Json(400);
        await cenario.Operador.Enviar("PUT", decisao, new { acao = "Aceitar", versao = versao - 1 }).Json(409);
        await cenario.Operador.Enviar("PUT", $"{rota}/questoes/99/decisao", new { acao = "Branco", versao }).Json(404);
        await cenario.Leitor.Enviar("PUT", decisao, new { acao = "Aceitar", versao }).Json(403);
        await cenario.OutroCliente.Enviar("PUT", decisao, new { acao = "Aceitar", versao }).Json(404);

        var aceita = await cenario.Operador.Enviar("PUT", decisao, new { acao = "Aceitar", versao }).Json(200);
        Assert.Equal(("Letra", "B", "Revisao"), (aceita.Texto("resposta"), aceita.Texto("letra"), aceita.Texto("origem")));
        Assert.Equal(versao + 1, aceita.GetProperty("versao").GetInt32());
        Assert.Equal(0, aceita.GetProperty("questoesPendentes").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, aceita.GetProperty("jobId").ValueKind);
        versao++;

        var quadro = $"{rota}/flags";
        await cenario.Operador.Enviar("PUT", quadro, new { flags = new { }, versao }).Json(400);
        await cenario.Operador.Enviar("PUT", quadro, new { flags = new { inexistente = true }, versao }).Json(400);
        await cenario.Operador.Enviar("PUT", quadro, new { flags = new { ausente = true }, versao = 1 }).Json(409);
        await cenario.Leitor.Enviar("PUT", quadro, new { flags = new { ausente = true }, versao }).Json(403);
        await cenario.OutroCliente.Enviar("PUT", quadro, new { flags = new { ausente = true }, versao }).Json(404);

        var flags = await cenario.Operador.Enviar("PUT", quadro, new { flags = new { ausente = true }, versao }).Json(200);
        Assert.Contains(
            flags.GetProperty("flags").EnumerateArray(),
            f => f.Texto("nome") == "ausente" && f.GetProperty("marcada").GetBoolean());
        versao++;
        Assert.Empty(cenario.Portas.Correcoes);

        await cenario.Operador.Enviar("POST", $"{rota}/confirmar", new { }).Json(400);
        await cenario.Leitor.Enviar("POST", $"{rota}/confirmar", new { versao }).Json(403);
        await cenario.OutroCliente.Enviar("POST", $"{rota}/confirmar", new { versao }).Json(404);
        var confirmado = await cenario.Operador.Enviar("POST", $"{rota}/confirmar", new { versao }).Json(202);
        Assert.Equal("Revisado", confirmado.Texto("estado"));
        Assert.NotNull(confirmado.Texto("jobId"));
        Assert.Equal((cenario.Portas.Simulados[0].Id, (long?)cenario.Portas.Alunos[1].Id), Assert.Single(cenario.Portas.Correcoes));
        await cenario.Operador.Enviar("POST", $"{rota}/confirmar", new { versao = versao + 1 }).Json(409);
        await cenario.Operador.Enviar("GET", "/revisao/proximo").Json(204);

        // Quem consome o cartão sabe o que foi decidido por uma pessoa.
        await using (var escopo = await cenario.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var revisado = Assert.Single(await escopo.ServiceProvider.GetRequiredService<IConsultaLeitura>()
                .CartoesValidosAsync(
                    cenario.Portas.Simulados[0].Id, cenario.Portas.Alunos[1].Id, TestContext.Current.CancellationToken));
            Assert.Equal(
                [5], revisado.Respostas.Where(r => r.Origem == OrigemRef.Revisada).Select(r => r.Numero));
        }

        // Em Lido e Revisado qualquer questão pode ser corrigida, e o resultado é recalculado.
        var corrigida = await cenario.Operador.Enviar(
            "PUT", $"/cartoes/{lido}/questoes/3/decisao",
            new { acao = "Corrigir", letra = "c", versao = await cenario.VersaoAsync(lido) }).Json(200);
        Assert.Equal("C", corrigida.Texto("letra"));
        Assert.NotNull(corrigida.Texto("jobId"));

        // A decisão humana sobrevive à releitura.
        var relido = await cenario.Operador.Enviar("POST", $"{rota}/reprocessar", new { motivo = "Calibração." }).Json(202);
        await cenario.AguardarJobAsync(relido.Texto("jobId"));
        var depois = await cenario.CartaoAsync(duvidoso);
        Assert.Equal("Revisado", depois.Texto("estado"));
        Assert.Equal("B", depois.GetProperty("questoes")[4].Texto("letra"));
    }

    [Fact]
    public async Task Quadro_todo_marcado_vai_para_revisao_e_simulado_encerrado_trava_as_decisoes()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, cartoes) = await cenario.LoteLidoAsync(new Pagina(
            Cenario.Qr(Cenario.Ana), Flags: ["ausente", "deficiente", "abandono", "transferido"]));
        var detalhe = await cenario.CartaoAsync(cartoes[0]);
        Assert.Equal("RequerRevisao", detalhe.Texto("estado"));
        var versao = detalhe.GetProperty("versao").GetInt32();

        cenario.Portas.Simulados[0] = cenario.Portas.Simulados[0] with { Situacao = SituacaoSimulado.Encerrado };

        var rota = $"/cartoes/{cartoes[0]}";
        await cenario.Operador.Enviar("PUT", $"{rota}/questoes/1/decisao", new { acao = "Branco", versao }).Json(409);
        await cenario.Operador.Enviar("PUT", $"{rota}/flags", new { flags = new { ausente = false }, versao }).Json(409);
        await cenario.Operador.Enviar("POST", $"{rota}/confirmar", new { versao }).Json(409);
        await cenario.Operador.Enviar("POST", $"{rota}/descartar", new { motivo = "Motivo.", versao }).Json(409);
        await cenario.Operador.Enviar("POST", $"{rota}/reprocessar", new { motivo = "Motivo." }).Json(409);
    }
}
