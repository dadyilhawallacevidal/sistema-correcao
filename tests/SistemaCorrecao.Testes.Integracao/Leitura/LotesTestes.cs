using System.Text;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class LotesTestes(ApiFixture api) : TesteDeApi(api)
{
    private static readonly byte[] Texto = Encoding.UTF8.GetBytes("isto não é um PDF");

    [Fact]
    public async Task Envio_recusa_arquivo_a_arquivo_sem_travar_o_lote()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var pdf = CartaoSintetico.Pdf(new Pagina(Cenario.Qr(Cenario.Ana)));

        var enviado = await cenario.Operador.Enviar("POST", "/lotes", Cenario.Envio(
            cenario.Simulado,
            ("turma.pdf", pdf),
            ("foto.pdf", Texto),
            ("quebrado.pdf", Encoding.Latin1.GetBytes("%PDF-1.4\nlixo")))).Json(202);
        await cenario.AguardarJobAsync(enviado.Texto("jobId"));

        Assert.Matches(@"\AL-\d{8}-001\z", enviado.Texto("codigo"));
        var arquivos = enviado.GetProperty("arquivos").EnumerateArray().ToList();
        Assert.Equal([true, false, false], arquivos.Select(a => a.GetProperty("aceito").GetBoolean()));
        Assert.Equal("O arquivo não é um PDF.", arquivos[1].Texto("motivo"));

        var lote = await cenario.Operador.Enviar("GET", $"/lotes/{enviado.Texto("id")}").Json(200);
        Assert.Equal("Concluido", lote.Texto("estado"));
        Assert.Equal(enviado.Texto("jobId"), lote.Texto("jobId"));
        Assert.Equal("Diagnóstica", lote.Texto("simuladoNome"));
        Assert.Equal("Operador dos dois", lote.Texto("enviadoPor"));
        Assert.Equal(1, lote.GetProperty("arquivos")[0].GetProperty("paginas").GetInt32());
    }

    [Fact]
    public async Task Envio_invalido_nao_cria_lote()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var pdf = CartaoSintetico.Pdf(new Pagina(null));

        var semValido = await cenario.Operador
            .Enviar("POST", "/lotes", Cenario.Envio(null, ("foto.pdf", Texto))).Json(400);
        Assert.True(semValido.GetProperty("errors").TryGetProperty("arquivos", out _));
        await cenario.Operador.Enviar("POST", "/lotes", new MultipartFormDataContent { { new StringContent("x"), "descricao" } })
            .Json(400);
        await cenario.Operador.Enviar("POST", "/lotes", Cenario.Envio("abc", ("a.pdf", pdf))).Json(400);
        await cenario.Operador.Enviar("POST", "/lotes", Cenario.Envio(Guid.NewGuid().ToString(), ("a.pdf", pdf))).Json(404);
        var encerrado = cenario.Portas.Simulados[1].PublicId.ToString();
        await cenario.Operador.Enviar("POST", "/lotes", Cenario.Envio(encerrado, ("a.pdf", pdf))).Json(409);
        await cenario.Leitor.Enviar("POST", "/lotes", Cenario.Envio(null, ("a.pdf", pdf))).Json(403);

        var lotes = await cenario.Operador.Enviar("GET", "/lotes").Json(200);
        Assert.Equal(0, lotes.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Consulta_de_lotes_respeita_filtros_perfil_unidade_e_cliente()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (lote, _) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13)));
        var hoje = DateTime.UtcNow.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);

        var lotes = await cenario.Operador
            .Enviar("GET", $"/lotes?simuladoId={cenario.Simulado}&estado=Concluido&de={hoje}&ate={hoje}").Json(200);
        Assert.Equal([lote], lotes.Ids());
        Assert.Equal(1, lotes.GetProperty("itens")[0].Em("contadores.lido").GetInt32());
        foreach (var filtro in new[] { "estado=Lendo", "estado=ConcluidoComPendencias", "ate=2000-01-01", $"simuladoId={Guid.NewGuid()}" })
        {
            var vazio = await cenario.Operador.Enviar("GET", $"/lotes?{filtro}").Json(200);
            Assert.Empty(vazio.Ids());
        }

        await cenario.Operador.Enviar("GET", "/lotes?ordenar=nome").Json(400);
        await cenario.Leitor.Enviar("GET", "/lotes").Json(403);
        await cenario.Leitor.Enviar("GET", $"/lotes/{lote}").Json(403);
        await cenario.Operador.Enviar("GET", "/lotes/abc").Json(400);
        await cenario.OutroCliente.Enviar("GET", $"/lotes/{lote}").Json(404);
        Assert.Empty((await cenario.OutroCliente.Enviar("GET", "/lotes").Json(200)).Ids());

        // O lote só tem cartão da outra unidade.
        await cenario.Restrito.Enviar("GET", $"/lotes/{lote}").Json(404);
        Assert.Empty((await cenario.Restrito.Enviar("GET", "/lotes").Json(200)).Ids());
    }

    [Fact]
    public async Task Estado_do_lote_para_usuario_de_unidade_considera_o_lote_inteiro()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        // As pendências (o repetido) são todas da outra unidade.
        var (lote, _) = await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana)),
            new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13)),
            new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13)));

        var detalhe = await cenario.Restrito.Enviar("GET", $"/lotes/{lote}").Json(200);
        Assert.Equal("ConcluidoComPendencias", detalhe.Texto("estado"));
        Assert.Equal((1, 0), (detalhe.Em("contadores.lido").GetInt32(), detalhe.Em("contadores.duplicado").GetInt32()));

        var pendentes = await cenario.Restrito.Enviar("GET", "/lotes?estado=ConcluidoComPendencias").Json(200);
        Assert.Equal([lote], pendentes.Ids());
        Assert.Equal("ConcluidoComPendencias", pendentes.GetProperty("itens")[0].Texto("estado"));
        Assert.Empty((await cenario.Restrito.Enviar("GET", "/lotes?estado=Concluido").Json(200)).Ids());
    }

    [Fact]
    public async Task Reprocessar_o_lote_rele_so_os_estados_pedidos()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (lote, cartoes) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Ana)), new Pagina(null));
        var rota = $"/lotes/{lote}/reprocessar";
        var pedido = new { apenas = new[] { "NaoIdentificado" }, motivo = "Template corrigido." };

        await cenario.Operador.Enviar("POST", rota, new { apenas = Array.Empty<string>(), motivo = "Motivo." }).Json(400);
        await cenario.Operador.Enviar("POST", rota, new { apenas = new[] { "Revisado" }, motivo = "Motivo." }).Json(400);
        await cenario.Operador.Enviar("POST", rota, new { apenas = new[] { "NaoIdentificado" } }).Json(400);
        await cenario.Operador.Enviar("POST", rota, new { apenas = new[] { "Erro" }, motivo = "Motivo." }).Json(409);
        await cenario.Leitor.Enviar("POST", rota, pedido).Json(403);
        await cenario.OutroCliente.Enviar("POST", rota, pedido).Json(404);

        var reprocessado = await cenario.Operador.Enviar("POST", rota, pedido).Json(202);
        Assert.Equal(1, reprocessado.GetProperty("cartoes").GetInt32());
        await cenario.AguardarJobAsync(reprocessado.Texto("jobId"));

        Assert.Equal("Lido", (await cenario.CartaoAsync(cartoes[0])).Texto("estado"));
        var relido = await cenario.CartaoAsync(cartoes[1]);
        Assert.Equal("NaoIdentificado", relido.Texto("estado"));
        Assert.Equal("Aberto", relido.Texto("alerta.situacao"));

        cenario.Portas.Simulados[0] = cenario.Portas.Simulados[0] with { Situacao = SituacaoSimulado.Encerrado };
        await cenario.Operador.Enviar("POST", rota, pedido).Json(409);
    }

    [Fact]
    public async Task Layout_que_nao_bate_com_a_prova_deixa_o_cartao_em_erro_e_o_reprocesso_recupera()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        cenario.Portas.QuestoesDaProva = 20;

        var (lote, cartoes) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Ana)));

        Assert.Equal("Erro", (await cenario.CartaoAsync(cartoes[0])).Texto("estado"));
        var detalhe = await cenario.Operador.Enviar("GET", $"/lotes/{lote}").Json(200);
        Assert.Equal("ConcluidoComPendencias", detalhe.Texto("estado"));
        var resumo = await cenario.Operador.Enviar("GET", $"/alertas/resumo?loteId={lote}").Json(200);
        Assert.Equal(1, resumo.GetProperty("erro").GetInt32());

        cenario.Portas.QuestoesDaProva = 32;
        var reprocessado = await cenario.Operador
            .Enviar("POST", $"/lotes/{lote}/reprocessar", new { apenas = new[] { "Erro" }, motivo = "Template corrigido." })
            .Json(202);
        await cenario.AguardarJobAsync(reprocessado.Texto("jobId"));

        Assert.Equal("Lido", (await cenario.CartaoAsync(cartoes[0])).Texto("estado"));
    }

    [Fact]
    public async Task Releitura_que_falha_pede_o_recalculo_de_quem_ja_tinha_nota()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, cartoes) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Ana)));
        cenario.Portas.Correcoes.Clear();
        cenario.Portas.QuestoesDaProva = 20;

        var reprocessado = await cenario.Operador
            .Enviar("POST", $"/cartoes/{cartoes[0]}/reprocessar", new { motivo = "Conferir." })
            .Json(202);
        await cenario.AguardarJobAsync(reprocessado.Texto("jobId"), "Falhou");

        Assert.Equal("Erro", (await cenario.CartaoAsync(cartoes[0])).Texto("estado"));
        Assert.Equal(
            (cenario.Portas.Simulados[0].Id, (long?)cenario.Portas.Alunos[0].Id), Assert.Single(cenario.Portas.Correcoes));
    }
}
