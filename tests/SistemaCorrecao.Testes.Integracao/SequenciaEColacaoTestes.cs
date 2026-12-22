namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Código sequencial por cliente e a colação dos nomes no PostgreSQL.</summary>
public sealed class SequenciaEColacaoTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Codigo_da_unidade_e_sequencial_por_cliente_mesmo_em_paralelo()
    {
        var criacoes = Enumerable.Range(0, 5).Select(i => M.A1.Admin.Http
            .Enviar("POST", "/unidades", new { nome = $"Escola paralela {i}" })
            .Json(201));
        var codigos = (await Task.WhenAll(criacoes)).Select(u => u.GetProperty("codigo").GetInt32()).Order().ToList();

        // O mundo já criou as unidades 1 e 2 de cada cliente.
        Assert.Equal([3, 4, 5, 6, 7], codigos);
        var deB = await M.B.Admin.Http.Enviar("GET", $"/unidades/{M.B.Unidade1}").Json(200);
        Assert.Equal(1, deB.GetProperty("codigo").GetInt32());
    }

    [Fact]
    public async Task Nome_unico_ignora_caixa_e_distingue_acento()
    {
        await M.A1.Admin.Http.Enviar("POST", "/unidades", new { nome = "Escola José" }).Json(201);

        await M.A1.Admin.Http.Enviar("POST", "/unidades", new { nome = "ESCOLA JOSÉ" }).Json(409);
        await M.A1.Admin.Http.Enviar("POST", "/unidades", new { nome = "Escola Jose" }).Json(201);

        var achadas = await M.A1.Admin.Http.Enviar("GET", "/unidades?busca=jOsE").Json(200);
        Assert.Equal(2, achadas.GetProperty("total").GetInt32());
        var curinga = await M.A1.Admin.Http.Enviar("GET", "/unidades?busca=%25").Json(200);
        Assert.Equal(0, curinga.GetProperty("total").GetInt32());
    }
}
