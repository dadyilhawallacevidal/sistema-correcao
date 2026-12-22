using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class AcoesDeCartaoTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Identificar_um_cartao_sem_QR_le_com_a_prova_do_aluno_escolhido()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, cartoes) = await cenario.LoteLidoAsync(new Pagina(null, new Dictionary<int, string> { [1] = "D" }));
        var rota = $"/cartoes/{cartoes[0]}/identificar";
        var versao = await cenario.VersaoAsync(cartoes[0]);
        var simuladoId = cenario.Simulado;
        var alunoId = cenario.Portas.Alunos[2].PublicId;

        await cenario.Operador.Enviar("POST", rota, new { simuladoId, versao }).Json(400);
        var desconhecido = await cenario.Operador
            .Enviar("POST", rota, new { simuladoId, alunoId = Guid.NewGuid(), versao }).Json(400);
        Assert.True(desconhecido.GetProperty("errors").TryGetProperty("alunoId", out _));
        await cenario.Operador.Enviar("POST", rota, new { simuladoId = Guid.NewGuid(), alunoId, versao }).Json(400);
        await cenario.Operador
            .Enviar("POST", rota, new { simuladoId = cenario.Portas.Simulados[1].PublicId, alunoId, versao }).Json(409);
        await cenario.Operador.Enviar("POST", rota, new { simuladoId, alunoId, versao = 1 }).Json(409);
        await cenario.Leitor.Enviar("POST", rota, new { simuladoId, alunoId, versao }).Json(403);
        await cenario.OutroCliente.Enviar("POST", rota, new { simuladoId, alunoId, versao }).Json(404);
        // Sem aluno, o cartão não é de unidade nenhuma.
        await cenario.Restrito.Enviar("POST", rota, new { simuladoId, alunoId, versao }).Json(404);

        var aceito = await cenario.Operador.Enviar("POST", rota, new { simuladoId, alunoId, versao }).Json(202);
        Assert.Equal(("Recebido", versao + 1), (aceito.Texto("estado"), aceito.GetProperty("versao").GetInt32()));
        await cenario.AguardarJobAsync(aceito.Texto("jobId"));

        var detalhe = await cenario.CartaoAsync(cartoes[0]);
        Assert.Equal("Lido", detalhe.Texto("estado"));
        Assert.Equal(Cenario.Carla, detalhe.Texto("aluno.matricula"));
        Assert.Equal("D", detalhe.GetProperty("questoes")[0].Texto("letra"));
        Assert.Equal(JsonValueKind.Null, detalhe.GetProperty("alerta").ValueKind);
        Assert.Contains((cenario.Portas.Simulados[0].Id, (long?)cenario.Portas.Alunos[2].Id), cenario.Portas.Correcoes);

        // A identificação manual continua valendo na releitura.
        var relido = await cenario.Operador
            .Enviar("POST", $"/cartoes/{cartoes[0]}/reprocessar", new { motivo = "Calibração ajustada." }).Json(202);
        Assert.Equal("Recebido", relido.Texto("estado"));
        await cenario.AguardarJobAsync(relido.Texto("jobId"));
        Assert.Equal(Cenario.Carla, (await cenario.CartaoAsync(cartoes[0])).Texto("aluno.matricula"));
    }

    [Fact]
    public async Task Duplicado_pode_passar_a_valer_e_o_descarte_libera_o_aluno()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, primeiros) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Ana)));
        var (_, segundos) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Ana)));
        var (primeiro, segundo) = (primeiros[0], segundos[0]);

        var duplicado = await cenario.CartaoAsync(segundo);
        Assert.Equal("Duplicado", duplicado.Texto("estado"));
        Assert.Equal(("Duplicado", "cartaoJaRecebido"), (duplicado.Texto("alerta.tipo"), duplicado.Texto("alerta.motivo")));
        Assert.Equal(primeiro, duplicado.Texto("alerta.cartaoValidoId"));
        var versao = duplicado.GetProperty("versao").GetInt32();

        var rota = $"/cartoes/{segundo}/tornar-valido";
        await cenario.Operador.Enviar("POST", rota, new { }).Json(400);
        await cenario.Operador.Enviar("POST", rota, new { versao = 1 }).Json(409);
        await cenario.Operador
            .Enviar("POST", $"/cartoes/{primeiro}/tornar-valido", new { versao = await cenario.VersaoAsync(primeiro) })
            .Json(409);
        await cenario.Leitor.Enviar("POST", rota, new { versao }).Json(403);
        await cenario.OutroCliente.Enviar("POST", rota, new { versao }).Json(404);

        var trocado = await cenario.Operador.Enviar("POST", rota, new { versao }).Json(202);
        Assert.Equal(("Lido", primeiro), (trocado.Texto("estado"), trocado.Texto("substituido")));
        Assert.NotNull(trocado.Texto("jobId"));
        var antigo = await cenario.CartaoAsync(primeiro);
        Assert.Equal("Duplicado", antigo.Texto("estado"));
        Assert.Equal(segundo, antigo.Texto("alerta.cartaoValidoId"));
        Assert.Equal(JsonValueKind.Null, (await cenario.CartaoAsync(segundo)).GetProperty("alerta").ValueKind);

        var descarte = $"/cartoes/{segundo}/descartar";
        var atual = await cenario.VersaoAsync(segundo);
        await cenario.Operador.Enviar("POST", descarte, new { motivo = "ab", versao = atual }).Json(400);
        await cenario.Operador.Enviar("POST", descarte, new { motivo = "Página ilegível.", versao = 1 }).Json(409);
        await cenario.Leitor.Enviar("POST", descarte, new { motivo = "Página ilegível.", versao = atual }).Json(403);
        await cenario.OutroCliente.Enviar("POST", descarte, new { motivo = "Página ilegível.", versao = atual }).Json(404);
        cenario.Portas.Correcoes.Clear();

        var descartado = await cenario.Operador
            .Enviar("POST", descarte, new { motivo = "Página ilegível.", versao = atual }).Json(200);
        Assert.Equal("Descartado", descartado.Texto("estado"));
        Assert.Equal((cenario.Portas.Simulados[0].Id, (long?)cenario.Portas.Alunos[0].Id), Assert.Single(cenario.Portas.Correcoes));
        await cenario.Operador
            .Enviar("POST", descarte, new { motivo = "De novo.", versao = atual + 1 }).Json(409);
        await cenario.Operador.Enviar("POST", $"/cartoes/{segundo}/reprocessar", new { motivo = "Motivo." }).Json(409);

        // Sem cartão válido, o antigo pode voltar a valer.
        var relido = await cenario.Operador
            .Enviar("POST", $"/cartoes/{primeiro}/reprocessar", new { motivo = "O outro foi descartado." }).Json(202);
        await cenario.AguardarJobAsync(relido.Texto("jobId"));
        Assert.Equal("Lido", (await cenario.CartaoAsync(primeiro)).Texto("estado"));
    }

    [Fact]
    public async Task Reprocessar_exige_motivo_e_respeita_perfil_e_cliente()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (_, cartoes) = await cenario.LoteLidoAsync(new Pagina(Cenario.Qr(Cenario.Ana)));
        var rota = $"/cartoes/{cartoes[0]}/reprocessar";

        await cenario.Operador.Enviar("POST", rota, new { motivo = "  " }).Json(400);
        await cenario.Leitor.Enviar("POST", rota, new { motivo = "Motivo." }).Json(403);
        await cenario.OutroCliente.Enviar("POST", rota, new { motivo = "Motivo." }).Json(404);
    }
}
