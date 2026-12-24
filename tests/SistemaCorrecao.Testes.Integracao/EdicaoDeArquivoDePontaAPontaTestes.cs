using System.Diagnostics;
using OmrEngine.Contracts;
using SkiaSharp;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Testes.Integracao.Templates;
using SistemaCorrecao.Testes.Unidade.Templates.Desenho;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>
/// Do cartão enviado como arquivo à leitura, sem portas falsas (US1, SC-002 e SC-006). O "arquivo" sintético é o
/// master que o próprio sistema desenha, baixado e enviado num template novo, como faria quem só tem a imagem.
/// </summary>
public sealed class EdicaoDeArquivoDePontaAPontaTestes(ApiFixture api) : TesteDePontaAPonta(api)
{
    private const string Matricula = "2027009002";

    [Fact]
    public async Task Cartao_enviado_e_editado_no_sistema_publica_e_e_lido_sem_divergencia()
    {
        await using var fabrica = FabricaDePontaAPonta();
        var gestor = fabrica.Como(M.A1.Admin.Http);
        var origem = await CriarDesenhadoAsync(gestor);
        var imagem = Guid.Parse(
            (await gestor.Enviar("POST", $"/templates/{origem}/desenho/imagens", Png(Logo())).Json(201)).Texto("imagemId"));
        await SalvarAsync(gestor, origem, 0, Desenhos.Padrao(
        [
            .. Desenhos.Adornos(),
            new ElementoTexto("paragrafo", 1200, 1100, 1100, 130, "Use caneta esferográfica azul ou preta.", 11),
            new ElementoImagem("logo", 1900, 2700, 220, 220, imagem),
        ]));
        var enviado = await EnviarComoArquivoAsync(gestor, origem, 41, questoes: 20, alternativas: 4);

        // Editar no sistema, recuperando o conteúdo.
        var convertido = await gestor
            .Enviar("POST", $"/templates/{enviado}/desenho/importar-de-arquivo", new { revisao = 0 })
            .Json(200);
        Assert.Empty(convertido.Em("problemas").EnumerateArray());
        Assert.True(convertido.Em("importado").GetBoolean());
        Assert.DoesNotContain("ocr-indisponivel", Codigos(convertido, "avisos"));
        var recuperados = convertido.Em("recuperados");
        Assert.True(recuperados.Em("textos").GetInt32() >= 2, recuperados.GetRawText());
        Assert.True(recuperados.Em("imagens").GetInt32() >= 1, recuperados.GetRawText());
        Assert.True(recuperados.Em("linhas").GetInt32() >= 1, recuperados.GetRawText());
        Assert.True(recuperados.Em("retangulos").GetInt32() >= 1, recuperados.GetRawText());

        await RenderizarAsync(gestor, enviado, 1);
        var versao = await gestor.Enviar("GET", $"/templates/{enviado}/layouts/2").Json(200);
        Assert.DoesNotContain(versao.Em("avisos").EnumerateArray(), a => a.Em("bloqueante").GetBoolean());
        await gestor.Enviar("POST", $"/templates/{enviado}/layouts/2/publicar").Json(200);
        await gestor.Enviar("POST", $"/templates/{enviado}/ativar").Json(200);

        // SC-002: as bolhas continuam onde o cartão enviado as tinha.
        var antes = Bolhas(await LayoutDaVersaoAsync(enviado, 1));
        var depois = Bolhas(await LayoutDaVersaoAsync(enviado, 2));
        Assert.Equal(antes.Keys.Order(), depois.Keys.Order());
        Assert.All(antes, b => Assert.True(
            Math.Abs(b.Value.X - depois[b.Key].X) <= 2 && Math.Abs(b.Value.Y - depois[b.Key].Y) <= 2,
            $"{b.Key}: {b.Value.X};{b.Value.Y} → {depois[b.Key].X};{depois[b.Key].Y}"));

        await LerCartaoPreenchidoAsync(gestor, enviado, 2, Matricula);
    }

    /// <summary>SC-006: a importação do <c>referencia-grade-dupla</c> responde em até 60 s.</summary>
    [Fact]
    public async Task Importacao_da_referencia_grade_dupla_responde_no_prazo()
    {
        await using var fabrica = FabricaDePontaAPonta();
        var gestor = fabrica.Como(M.A1.Admin.Http);
        var (documento, _) = DesenhosDeTeste.Referencia("referencia-grade-dupla");
        var origem = (await gestor.Enviar("POST", "/templates", new
        {
            tipo = "Prova", codigoQr = 43, nome = "Referência", qtdQuestoes = 60, qtdAlternativas = 5,
            origemMaster = "Desenho",
        }).Json(201)).Texto("id");
        await SalvarAsync(gestor, origem, 0, documento);
        var enviado = await EnviarComoArquivoAsync(gestor, origem, 44, questoes: 60, alternativas: 5);

        var relogio = Stopwatch.StartNew();
        var convertido = await gestor
            .Enviar("POST", $"/templates/{enviado}/desenho/importar-de-arquivo", new { revisao = 0 })
            .Json(200);
        relogio.Stop();

        TestContext.Current.TestOutputHelper?.WriteLine(
            $"SC-006: {relogio.Elapsed.TotalSeconds:F1} s, {convertido.Em("recuperados").GetRawText()}");
        Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(60), $"Importação em {relogio.Elapsed}.");
        Assert.Empty(convertido.Em("problemas").EnumerateArray());
        Assert.NotEqual(JsonValueKind.Null, convertido.Em("recuperados").ValueKind);
    }

    /// <summary>
    /// Um brasão de traço (anel, faixa e triângulo). Um bloco maciço escuro desse tamanho, em vez disso, desloca o
    /// alinhamento da leitura do motor (registrado em <c>desvios-l4.md</c>).
    /// </summary>
    private static byte[] Logo()
    {
        using var bitmap = new SKBitmap(200, 200);
        using (var tela = new SKCanvas(bitmap))
        {
            tela.Clear(SKColors.White);
            using var traco = new SKPaint
            {
                Color = new SKColor(0x10, 0x40, 0xA0), Style = SKPaintStyle.Stroke, StrokeWidth = 14, IsAntialias = true,
            };
            tela.DrawCircle(100, 100, 85, traco);
            tela.DrawLine(30, 120, 170, 120, traco);
            tela.DrawLine(60, 120, 100, 50, traco);
            tela.DrawLine(100, 50, 140, 120, traco);
        }

        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> FabricaDePontaAPonta()
        => Api.CriarFabrica(new()
        {
            ["Jobs:Servidor"] = "true", ["Jobs:Fila"] = $"arquivo-{Guid.NewGuid():N}",
        });

    /// <summary>
    /// Gera e publica o desenho de <paramref name="origem"/> (revisão 1), baixa o master e o envia como arquivo num
    /// template novo, com layout extraído e publicado.
    /// </summary>
    private static async Task<string> EnviarComoArquivoAsync(
        HttpClient gestor, string origem, int codigoQr, int questoes, int alternativas)
    {
        await RenderizarAsync(gestor, origem, 1);
        await gestor.Enviar("POST", $"/templates/{origem}/layouts/1/publicar").Json(200);
        using var download = await gestor.Enviar("GET", $"/templates/{origem}/master");
        Assert.Equal(200, (int)download.StatusCode);
        var master = await download.Content.ReadAsByteArrayAsync(Ct);

        var id = (await gestor.Enviar("POST", "/templates", new
        {
            tipo = "Prova", codigoQr, nome = $"Enviado {codigoQr}", qtdQuestoes = questoes,
            qtdAlternativas = alternativas, qtdFlags = 4, qtdCodigoDeficiencia = 0,
        }).Json(201)).Texto("id");
        await gestor.Enviar("PUT", $"/templates/{id}/master", Png(master)).Json(200);
        await ExtrairAsync(gestor, id, "Cartão enviado", "Concluido");
        await gestor.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
        return id;
    }

    /// <summary>Centro de cada bolha de questão e de flag, por nome.</summary>
    private static Dictionary<string, (double X, double Y)> Bolhas(TemplateLayout layout)
        => layout.Questoes
            .SelectMany(q => q.Alternativas.Select(b => (Nome: $"{q.Numero}{b.Letra}", b.X, b.Y)))
            .Concat(layout.Flags.Select(f => (Nome: f.Key, f.Value.X, f.Value.Y)))
            .ToDictionary(b => b.Nome, b => ((double)b.X, (double)b.Y));
}
