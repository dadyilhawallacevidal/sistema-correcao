using OpenCvSharp;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class CartoesTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Lista_com_filtros_e_so_o_que_o_usuario_pode_ver()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (lote, cartoes) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana)), new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13)), new Pagina(null));

        async Task<IEnumerable<string>> Listar(string filtro, HttpClient? quem = null)
            => (await (quem ?? cenario.Operador).Enviar("GET", $"/cartoes?{filtro}").Json(200)).Ids().Order();

        Assert.Equal(cartoes.Order(), await Listar($"loteId={lote}"));
        Assert.Equal(cartoes.Order(), await Listar($"simuladoId={cenario.Simulado}"));
        Assert.Equal(new[] { cartoes[0], cartoes[1] }.Order(), await Listar("estado=Lido"));
        Assert.Equal([cartoes[1]], await Listar("busca=Bruno"));
        Assert.Equal([cartoes[1]], await Listar($"unidadeId={M.A1.Unidade2}"));
        Assert.Equal([cartoes[0]], await Listar($"turmaId={cenario.Portas.Turmas[0].PublicId}"));
        Assert.Empty(await Listar($"loteId={Guid.NewGuid()}"));
        Assert.Empty(await Listar($"turmaId={Guid.NewGuid()}"));

        var item = (await cenario.Operador.Enviar("GET", $"/cartoes?busca={Cenario.Ana}").Json(200)).GetProperty("itens")[0];
        Assert.Equal("Ana Exemplo", item.Texto("alunoNome"));
        Assert.Equal("5º ano B", item.Texto("turmaNome"));
        Assert.Equal([cartoes[0]], await Listar($"busca={item.GetProperty("numero").GetInt64()}"));

        Assert.Equal([cartoes[0]], await Listar($"loteId={lote}", cenario.Restrito));
        Assert.Empty(await Listar($"loteId={lote}", cenario.OutroCliente));
        await cenario.Operador.Enviar("GET", "/cartoes?tamanho=1000").Json(400);
        await cenario.Operador.Enviar("GET", "/cartoes?estado=Qualquer").Json(400);
        await cenario.Leitor.Enviar("GET", "/cartoes").Json(403);
    }

    [Fact]
    public async Task Detalhe_imagem_e_recorte_do_cartao()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, cartoes) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana), new Dictionary<int, string> { [1] = "B" }),
            new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13)));
        var rota = $"/cartoes/{cartoes[0]}";

        var detalhe = await cenario.CartaoAsync(cartoes[0]);
        var questao = detalhe.GetProperty("questoes")[0];
        var bolha = CartaoSintetico.Layout.Questoes[0].Alternativas[0];
        var marca = questao.GetProperty("marcas")[0];
        Assert.Equal((int)Math.Floor(bolha.X - bolha.Raio), marca.Em("regiao.x").GetInt32());
        Assert.True(marca.Em("regiao.largura").GetInt32() >= 2 * (int)bolha.Raio);
        Assert.True(questao.Em("regiao.largura").GetInt32() > marca.Em("regiao.largura").GetInt32() * 3);
        Assert.Equal("B", questao.Texto("sugestao.letra"));
        Assert.Equal(4, detalhe.GetProperty("flags").GetArrayLength());
        Assert.Equal(JsonValueKind.Null, detalhe.GetProperty("alerta").ValueKind);
        Assert.DoesNotContain("gabarito", detalhe.GetRawText(), StringComparison.OrdinalIgnoreCase);

        async Task<Mat> Png(string caminho)
        {
            using var resposta = await cenario.Operador.Enviar("GET", caminho);
            Assert.Equal("image/png", resposta.Content.Headers.ContentType!.MediaType);
            Assert.True(resposta.Headers.CacheControl!.NoStore);
            return Cv2.ImDecode(await resposta.Content.ReadAsByteArrayAsync(Ct), ImreadModes.Grayscale);
        }

        using var alinhada = await Png($"{rota}/imagem");
        using var original = await Png($"{rota}/imagem?tipo=original");
        using var recorte = await Png($"{rota}/questoes/1/recorte");
        Assert.Equal((2480, 1654), (alinhada.Width, original.Width));
        Assert.InRange(recorte.Width, 2 * questao.Em("regiao.largura").GetInt32(), 1200);

        await cenario.Operador.Enviar("GET", $"{rota}/imagem?tipo=outra").Json(400);
        await cenario.Operador.Enviar("GET", $"{rota}/imagem?tipo=7").Json(400);
        await cenario.Operador.Enviar("GET", $"{rota}/questoes/99/recorte").Json(404);
        await cenario.Operador.Enviar("GET", $"{rota}/questoes/x/recorte").Json(400);
        await cenario.Operador.Enviar("GET", "/cartoes/abc").Json(400);
        foreach (var caminho in new[] { rota, $"{rota}/imagem", $"{rota}/questoes/1/recorte" })
        {
            await cenario.Leitor.Enviar("GET", caminho).Json(403);
            await cenario.OutroCliente.Enviar("GET", caminho).Json(404);
        }

        await cenario.Restrito.Enviar("GET", rota).Json(200);
        await cenario.Restrito.Enviar("GET", $"/cartoes/{cartoes[1]}").Json(404);
    }

    [Fact]
    public async Task Cartao_sem_leitura_so_tem_a_imagem_original()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        // Sem simulado no lote e sem QR, não há como escolher o layout.
        var enviado = await cenario.Operador
            .Enviar("POST", "/lotes", Cenario.Envio(null, ("a.pdf", CartaoSintetico.Pdf(new Pagina(null)))))
            .Json(202);
        await cenario.AguardarJobAsync(enviado.Texto("jobId"));
        var id = (await cenario.Operador.Enviar("GET", "/cartoes").Json(200)).Ids().Single();

        var detalhe = await cenario.CartaoAsync(id);
        Assert.Equal("NaoIdentificado", detalhe.Texto("estado"));
        Assert.Equal(JsonValueKind.Null, detalhe.GetProperty("leitura").ValueKind);
        Assert.Equal(0, detalhe.GetProperty("questoes").GetArrayLength());
        await cenario.Operador.Enviar("GET", $"/cartoes/{id}/imagem").Json(404);
        await cenario.Operador.Enviar("GET", $"/cartoes/{id}/imagem?tipo=original").Json(200);
        await cenario.Operador.Enviar("GET", $"/cartoes/{id}/questoes/1/recorte").Json(409);
    }
}
