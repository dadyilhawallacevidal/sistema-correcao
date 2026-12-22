using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class AlertasTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Cada_problema_do_QR_vira_o_alerta_do_contrato()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var (lote, cartoes) = await cenario.LoteLidoAsync(
            new Pagina("isto não é o nosso QR"),
            new Pagina(Cenario.Qr(Cenario.Ana, simulado: 99)),
            new Pagina(Cenario.Qr("2027999999")),
            new Pagina(Cenario.Qr(Cenario.Ana, template: 99)),
            new Pagina(Cenario.Qr(Cenario.Ana, template: 33)),
            new Pagina(Cenario.Qr(Cenario.Ana, simulado: 8)));

        var pagina = await cenario.Operador.Enviar("GET", $"/alertas?loteId={lote}&tamanho=50").Json(200);
        var alertas = pagina.GetProperty("itens").EnumerateArray().ToDictionary(a => a.Texto("cartaoId"));
        Assert.Equal(
            [
                "formatoInvalido", "simuladoDesconhecido", "matriculaInexistente", "templateDesconhecido",
                "diferenteDaProva", "simuladoDiferenteDoLote",
            ],
            cartoes.Select(c => alertas[c].Texto("motivo")));
        Assert.Equal("2027999999", alertas[cartoes[2]].Texto("matriculaLida"));
        Assert.Equal(1, alertas[cartoes[0]].GetProperty("cartaoVersao").GetInt32() - 1);

        var resumo = await cenario.Operador.Enviar("GET", $"/alertas/resumo?simuladoId={cenario.Simulado}").Json(200);
        Assert.Equal(2, resumo.GetProperty("qrIlegivel").GetInt32());
        Assert.Equal(1, resumo.GetProperty("alunoDesconhecido").GetInt32());
        Assert.Equal(3, resumo.GetProperty("templateIncompativel").GetInt32());
        Assert.Equal(0, resumo.GetProperty("duplicado").GetInt32());

        var filtrados = await cenario.Operador.Enviar("GET", "/alertas?tipo=AlunoDesconhecido").Json(200);
        Assert.Equal(1, filtrados.GetProperty("total").GetInt32());
        Assert.Empty((await cenario.Operador.Enviar("GET", "/alertas?situacao=Resolvido").Json(200)).Ids());

        // Só resta descartar o cartão de outra prova.
        await cenario.Operador.Enviar("POST", $"/cartoes/{cartoes[4]}/identificar", new
        {
            simuladoId = cenario.Simulado,
            alunoId = cenario.Portas.Alunos[0].PublicId,
            versao = await cenario.VersaoAsync(cartoes[4]),
        }).Json(409);
        await cenario.Operador.Enviar("POST", $"/cartoes/{cartoes[4]}/descartar", new
        {
            motivo = "Cartão de outra prova.",
            versao = await cenario.VersaoAsync(cartoes[4]),
        }).Json(200);
        var descartados = await cenario.Operador.Enviar("GET", "/alertas?situacao=Descartado").Json(200);
        Assert.Equal(1, descartados.GetProperty("total").GetInt32());

        await cenario.Operador.Enviar("GET", "/alertas?tipo=Outro").Json(400);
        await cenario.Operador.Enviar("GET", "/alertas?tamanho=0").Json(400);
        await cenario.Operador.Enviar("GET", "/alertas/resumo?simuladoId=x").Json(400);
        await cenario.Leitor.Enviar("GET", "/alertas").Json(403);
        await cenario.Leitor.Enviar("GET", "/alertas/resumo").Json(403);
        Assert.Empty((await cenario.OutroCliente.Enviar("GET", "/alertas").Json(200)).Ids());
        Assert.Equal(0, (await cenario.OutroCliente.Enviar("GET", "/alertas/resumo").Json(200)).GetProperty("qrIlegivel").GetInt32());
        Assert.Empty((await cenario.Restrito.Enviar("GET", "/alertas").Json(200)).Ids());
    }

    [Fact]
    public async Task A_porta_de_consulta_entrega_pendencias_lidos_e_validos()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        await cenario.LoteLidoAsync(
            new Pagina(Cenario.Qr(Cenario.Ana), new Dictionary<int, string> { [1] = "A" }),
            new Pagina(Cenario.Qr(Cenario.Bruno, turma: 13), Meias: new Dictionary<int, char> { [5] = 'B' }),
            new Pagina(null));

        await using var escopo = await cenario.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var porta = escopo.ServiceProvider.GetRequiredService<IConsultaLeitura>();

        var (simulado, encerrado) = (cenario.Portas.Simulados[0].Id, cenario.Portas.Simulados[1].Id);
        var (idDaAna, idDoBruno) = (cenario.Portas.Alunos[0].Id, cenario.Portas.Alunos[1].Id);
        Assert.Equal(new PendenciasDeLeitura(1, 1, 0), await porta.PendenciasAsync(simulado, null, Ct));
        Assert.Equal(3, (await porta.CartoesLidosAsync([simulado, encerrado], null, Ct))[simulado]);
        // Na unidade do Bruno só o cartão dele conta: a revisão é dele e o cartão sem aluno não é de ninguém.
        var unidadeDoBruno = cenario.Portas.Turmas[1].UnidadeId;
        var unidadeDaAna = cenario.Portas.Turmas[0].UnidadeId;
        Assert.Equal(new PendenciasDeLeitura(1, 0, 0), await porta.PendenciasAsync(simulado, unidadeDoBruno, Ct));
        Assert.Equal(new PendenciasDeLeitura(0, 0, 0), await porta.PendenciasAsync(simulado, unidadeDaAna, Ct));
        Assert.Equal(1, (await porta.CartoesLidosAsync([simulado], unidadeDaAna, Ct))[simulado]);
        var validos = await porta.CartoesValidosAsync(simulado, null, Ct);
        Assert.Equal([idDaAna, idDoBruno], validos.Select(v => v.AlunoId).Order());
        var ana = Assert.Single(await porta.CartoesValidosAsync(simulado, idDaAna, Ct));
        Assert.Equal(EstadoCartao.Lido, ana.Estado);
        Assert.Equal(32, ana.Respostas.Count);
        Assert.Equal(new RespostaRef(1, TipoResposta.Letra, 'A'), ana.Respostas[0]);
        Assert.All(ana.Flags, f => Assert.False(f.Marcada));

        await using var deFora = await cenario.Fabrica.EscopoDoClienteAsync(M.B.Admin, M.B);
        Assert.Empty(await deFora.ServiceProvider.GetRequiredService<IConsultaLeitura>().CartoesValidosAsync(simulado, null, Ct));
    }
}
