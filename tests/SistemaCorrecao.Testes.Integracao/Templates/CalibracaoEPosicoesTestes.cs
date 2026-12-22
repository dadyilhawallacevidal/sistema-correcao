namespace SistemaCorrecao.Testes.Integracao.Templates;

public sealed class CalibracaoEPosicoesTestes(ApiFixture api) : TesteDeTemplates(api)
{
    [Fact]
    public async Task Calibracao_comeca_nos_padroes_e_cada_gravacao_cria_uma_versao()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var rota = $"/templates/{await CriarAsync(http)}/calibracao";

        var padrao = await http.Enviar("GET", rota).Json(200);
        Assert.Equal(0, padrao.Em("versao").GetInt32());
        Assert.Equal(JsonValueKind.Null, padrao.Em("valores.limiarMarcada").ValueKind);
        Assert.Equal(0.65m, padrao.Em("efetivos.limiarMarcada").GetDecimal());

        var erro = await http.Enviar("PUT", rota, new { limiarMarcada = 0.2m, nivelTintaSolida = 300 }).Json(400);
        Assert.True(erro.Em("errors").TryGetProperty("limiarMarcada", out _), erro.GetRawText());
        Assert.True(erro.Em("errors").TryGetProperty("nivelTintaSolida", out _), erro.GetRawText());
        await http.Enviar("PUT", rota, new { limiarDuvidoso = 0.7m }).Json(400);

        await http.Enviar("PUT", rota, new { limiarMarcada = 0.7m, detectarMarcaForaDaBolha = false }).Json(200);
        var segunda = await http.Enviar("PUT", rota, new { razaoRasura = 0.9m }).Json(200);
        Assert.Equal(2, segunda.Em("versao").GetInt32());

        var atual = await http.Enviar("GET", rota).Json(200);
        Assert.Equal(2, atual.Em("versao").GetInt32());
        Assert.Equal(0.9m, atual.Em("valores.razaoRasura").GetDecimal());
        Assert.Equal(JsonValueKind.Null, atual.Em("valores.limiarMarcada").ValueKind);
        Assert.True(atual.Em("efetivos.detectarMarcaForaDaBolha").GetBoolean());
    }

    [Fact]
    public async Task Posicoes_sao_conferidas_contra_a_pagina_e_as_bolhas_do_layout()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarComLayoutAsync(http);
        var rota = $"/templates/{id}/posicoes";
        var bolha = Embutido.Questoes[0].Alternativas[0];

        var erro = await http.Enviar("PUT", rota, new
        {
            posicoes = new object[]
            {
                new { campo = "Nome", x = 2000, y = 180, largura = 600, altura = 70 },
                new { campo = "Turma", x = (int)bolha.X - 10, y = (int)bolha.Y - 10, largura = 20, altura = 20 },
                new { campo = "Qr", x = 800, y = 800, largura = 100, altura = 100 },
            },
        }).Json(400);
        foreach (var chave in new[] { "posicoes[0]", "posicoes[1]", "posicoes[2]" })
        {
            Assert.True(erro.Em("errors").TryGetProperty(chave, out _), erro.GetRawText());
        }

        var salvas = await http.Enviar("PUT", rota, new
        {
            posicoes = new object[]
            {
                new { campo = "Nome", x = 700, y = 200, largura = 1500, altura = 70, tamanhoFonte = 14 },
                new { campo = "Qr", x = 120, y = 120, largura = 500, altura = 500 },
            },
        }).Json(200);
        Assert.Equal(5, salvas.Em("posicoes").GetArrayLength());

        var detalhe = await http.Enviar("GET", $"/templates/{id}").Json(200);
        var nome = detalhe.Em("posicoes").EnumerateArray().Single(p => p.Texto("campo") == "Nome");
        Assert.Equal((200, 14), (nome.Em("y").GetInt32(), nome.Em("tamanhoFonte").GetInt32()));
        var qr = detalhe.Em("posicoes")[0];
        Assert.Equal(120, qr.Em("x").GetInt32());
        Assert.False(qr.TryGetProperty("tamanhoFonte", out _));

        // Substituição das cinco: o que não veio volta ao padrão.
        var depois = await http.Enviar("PUT", rota, new
        {
            posicoes = new object[] { new { campo = "Matricula", x = 700, y = 280, largura = 700, altura = 60 } },
        }).Json(200);
        var porCampo = depois.Em("posicoes").EnumerateArray().ToDictionary(p => p.Texto("campo"));
        Assert.Equal(180, porCampo["Nome"].Em("y").GetInt32());
        Assert.Equal(280, porCampo["Matricula"].Em("y").GetInt32());
        Assert.Equal(100, porCampo["Qr"].Em("x").GetInt32());
    }

    [Fact]
    public async Task Posicoes_sao_conferidas_de_novo_ao_publicar()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarAsync(http);
        var bolha = Embutido.Questoes[0].Alternativas[0];
        // Sem layout não há bolhas: a posição é aceita.
        await http.Enviar("PUT", $"/templates/{id}/posicoes", new
        {
            posicoes = new object[]
            {
                new { campo = "Turma", x = (int)bolha.X - 10, y = (int)bolha.Y - 10, largura = 20, altura = 20 },
            },
        }).Json(200);
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);
        await ExtrairAsync(http, id, "Primeira extração", "Concluido");

        var erro = await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(409);

        Assert.Equal("estado-invalido", erro.Texto("codigo"));
        Assert.Equal(["posicoes.Turma"], erro.Em("errors").EnumerateObject().Select(p => p.Name));
        Assert.Equal("Rascunho", (await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200)).Texto("situacao"));

        await http.Enviar("PUT", $"/templates/{id}/posicoes", new { posicoes = Array.Empty<object>() }).Json(200);
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
    }
}
