using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using OpenCvSharp;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class LeituraDePontaAPontaTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Le_um_PDF_de_dois_cartoes_um_identificado_pelo_QR_e_um_nao()
    {
        await using var cenario = await Cenario.CriarAsync(Api, M);
        var marcas = new Dictionary<int, string> { [1] = "A", [2] = "B", [4] = "AC", [9] = "D", [32] = "C" };
        var pdf = CartaoSintetico.Pdf(new Pagina(Cenario.Qr(Cenario.Ana), marcas), new Pagina(null, marcas));

        var relogio = Stopwatch.StartNew();
        var enviado = await cenario.Operador
            .Enviar("POST", "/lotes", Cenario.Envio(cenario.Simulado, ("turma.pdf", pdf)))
            .Json(202);
        await cenario.AguardarJobAsync(enviado.Texto("jobId"));
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"PDF sintético de 2 cartões, do envio ao fim do job: {relogio.ElapsedMilliseconds} ms");

        var lote = await cenario.Operador.Enviar("GET", $"/lotes/{enviado.Texto("id")}").Json(200);
        Assert.Equal("ConcluidoComPendencias", lote.Texto("estado"));
        Assert.Equal(2, lote.GetProperty("totalPaginas").GetInt32());
        Assert.Equal(1, lote.Em("contadores.lido").GetInt32());
        Assert.Equal(1, lote.Em("contadores.naoIdentificado").GetInt32());

        var cartoes = await cenario.Operador.Enviar("GET", $"/cartoes?loteId={enviado.Texto("id")}").Json(200);
        var porPagina = cartoes.GetProperty("itens").EnumerateArray()
            .ToDictionary(c => c.GetProperty("pagina").GetInt32(), c => c.Texto("id"));

        var lido = await cenario.CartaoAsync(porPagina[1]);
        Assert.Equal("Lido", lido.Texto("estado"));
        Assert.True(lido.GetProperty("qrLido").GetBoolean());
        Assert.Equal(Cenario.Ana, lido.Texto("aluno.matricula"));
        Assert.Equal("0.3.0", lido.Texto("leitura.versaoMotor"));
        var questoes = lido.GetProperty("questoes").EnumerateArray().ToList();
        Assert.Equal(32, questoes.Count);
        foreach (var questao in questoes)
        {
            var esperado = marcas.GetValueOrDefault(questao.GetProperty("numero").GetInt32()) switch
            {
                null => ("Branco", null),
                { Length: 1 } letra => ("Letra", letra),
                _ => ("Multipla", (string?)null),
            };
            Assert.Equal(esperado, (questao.Texto("resposta"), questao.GetProperty("letra").GetString()));
        }

        var semQr = await cenario.CartaoAsync(porPagina[2]);
        Assert.Equal("NaoIdentificado", semQr.Texto("estado"));
        Assert.False(semQr.GetProperty("qrLido").GetBoolean());
        Assert.Equal(JsonValueKind.Null, semQr.GetProperty("aluno").ValueKind);
        Assert.Equal(("QrIlegivel", "naoDecodificado"), (semQr.Texto("alerta.tipo"), semQr.Texto("alerta.motivo")));
        Assert.Equal(32, semQr.GetProperty("questoes").GetArrayLength());

        // A imagem alinhada está no espaço do layout: a bolha marcada é escura nas coordenadas dele.
        using var resposta = await cenario.Operador.Enviar("GET", $"/cartoes/{porPagina[1]}/imagem");
        Assert.Equal("image/png", resposta.Content.Headers.ContentType!.MediaType);
        using var imagem = Cv2.ImDecode(await resposta.Content.ReadAsByteArrayAsync(Ct), ImreadModes.Grayscale);
        Assert.Equal((2480, 3508), (imagem.Width, imagem.Height));
        var alternativas = CartaoSintetico.Layout.Questoes[0].Alternativas;
        Assert.True(Cinza(imagem, alternativas[0]) < 80, "A bolha A da questão 1 devia estar pintada.");
        Assert.True(Cinza(imagem, alternativas[2]) > 150, "A bolha C da questão 1 devia estar limpa.");

        await using (var escopo = await cenario.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1))
        {
            var duracoes = await escopo.ServiceProvider.GetRequiredService<AppDbContext>()
                .Set<LeituraOmr>()
                .AsNoTracking()
                .Select(l => l.DuracaoMs)
                .ToListAsync(Ct);
            TestContext.Current.TestOutputHelper!.WriteLine($"Motor, por cartão: {string.Join(" e ", duracoes)} ms");
        }

        // O aluno identificado vai para a correção; o outro não.
        var (simulado, aluno) = Assert.Single(cenario.Portas.Correcoes);
        Assert.Equal((cenario.Portas.Simulados[0].Id, cenario.Portas.Alunos[0].Id), (simulado, aluno!.Value));
        Assert.Equal(cenario.Portas.LayoutId, cenario.Portas.LayoutFixado);
    }

    private static double Cinza(Mat imagem, BolhaLayout bolha)
    {
        var lado = (int)bolha.Raio;
        using var area = new Mat(imagem, new Rect((int)bolha.X - (lado / 2), (int)bolha.Y - (lado / 2), lado, lado));
        return Cv2.Mean(area).Val0;
    }
}
