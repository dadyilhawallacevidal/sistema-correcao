using System.Net;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Contrato <c>api-desenho-v2</c>: as imagens do template (US4).</summary>
public sealed class ImagensDoDesenhoTestes(ApiFixture api) : TesteDeDesenho(api)
{
    private const int LimiteDoArquivo = 5 * 1024 * 1024;

    [Fact]
    public async Task Envia_lista_entrega_protege_a_referenciada_apaga_e_audita()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var operador = fabrica.Como(M.Multi.Http);
        var id = await CriarDesenhadoAsync(http);
        var rota = $"/templates/{id}/desenho/imagens";

        using var envio = await http.Enviar("POST", rota, Png(Imagens.Png(3000, 1500)));
        Assert.Equal(HttpStatusCode.Created, envio.StatusCode);
        using var corpo = JsonDocument.Parse(await envio.Content.ReadAsStringAsync(Ct));
        var enviada = corpo.RootElement;
        var imagem = enviada.Texto("imagemId");
        Assert.EndsWith($"{rota}/{imagem}", envio.Headers.Location!.ToString(), StringComparison.OrdinalIgnoreCase);
        // O lado maior é limitado à largura do master.
        Assert.Equal((2480, 1240), (enviada.Em("largura").GetInt32(), enviada.Em("altura").GetInt32()));
        Assert.False(enviada.Em("referenciada").GetBoolean());
        Assert.Equal((2480, 1240), await PngAsync(operador, $"{rota}/{imagem}"));

        await SalvarAsync(http, id, 0, Desenhos.Padrao(new ElementoImagem("img", 1800, 700, 300, 150, Guid.Parse(imagem))));
        var listada = Assert.Single((await operador.Enviar("GET", rota).Json(200)).EnumerateArray());
        Assert.True(listada.Em("referenciada").GetBoolean());
        var negada = await http.Enviar("DELETE", $"{rota}/{imagem}").Json(409);
        Assert.Equal("estado-invalido", negada.Texto("codigo"));

        await SalvarAsync(http, id, 1, Desenhos.Padrao());
        using (var apagada = await http.Enviar("DELETE", $"{rota}/{imagem}"))
        {
            Assert.Equal(HttpStatusCode.NoContent, apagada.StatusCode);
        }

        await http.Enviar("GET", $"{rota}/{imagem}").Json(404);
        await http.Enviar("DELETE", $"{rota}/{imagem}").Json(404);
        Assert.Empty((await http.Enviar("GET", rota).Json(200)).EnumerateArray());
        var auditoria = await AuditoriaDoAdminAsync(fabrica);
        Assert.Contains("template 40: imagem enviada", auditoria);
        Assert.Contains("template 40: imagem apagada", auditoria);
    }

    [Fact]
    public async Task Recusa_formato_tamanho_conteudo_ilegivel_limite_e_origem_arquivo()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(M.A1.Admin.Http);
        var id = await CriarDesenhadoAsync(http);
        var rota = $"/templates/{id}/desenho/imagens";

        Task<JsonElement> Enviar(byte[] conteudo, int esperado, string parte = "arquivo")
            => http.Enviar("POST", rota, HttpDeTeste.Arquivo(conteudo, "image/png", parte)).Json(esperado);

        Assert.Equal("tipo-nao-suportado", (await Enviar("GIF89a........"u8.ToArray(), 415)).Texto("codigo"));
        var grande = new byte[LimiteDoArquivo + 1];
        Imagens.Png(4, 4).CopyTo(grande, 0);
        await Enviar(grande, 413);
        byte[] ilegivel = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        foreach (var invalida in new[] { ilegivel, Imagens.Png(4001, 4) })
        {
            Assert.True((await Enviar(invalida, 400)).Em("errors").TryGetProperty("arquivo", out _));
        }

        Assert.True((await Enviar(Imagens.Png(4, 4), 400, "outro")).Em("errors").TryGetProperty("arquivo", out _));

        for (var i = 0; i < 20; i++)
        {
            await EnviarImagemAsync(http, id, lado: 4);
        }

        Assert.Equal("limite-imagens", (await Enviar(Imagens.Png(4, 4), 400)).Texto("codigo"));
        Assert.Equal(20, (await http.Enviar("GET", rota).Json(200)).GetArrayLength());

        var deArquivo = await CriarAsync(http);
        var recusa = await http
            .Enviar("POST", $"/templates/{deArquivo}/desenho/imagens", Png(Imagens.Png(4, 4)))
            .Json(409);
        Assert.Equal("estado-invalido", recusa.Texto("codigo"));
        // Ler não depende da origem.
        Assert.Empty((await http.Enviar("GET", $"/templates/{deArquivo}/desenho/imagens").Json(200)).EnumerateArray());
    }

    [Fact]
    public async Task Operador_so_le_unidade_nao_grava_e_outro_cliente_nao_encontra()
    {
        await using var fabrica = Fabrica();
        var admin = fabrica.Como(M.A1.Admin.Http);
        var operador = fabrica.Como(M.Multi.Http);
        var leitor = fabrica.Como(M.A1.Leitor.Http);
        var restrito = fabrica.Como((await M.CriarContaAsync(M.A1.Admin.Http, M.A1.Dominio, new
        {
            nome = "Gestor de unidade",
            email = $"gestor-imagens-{M.Sufixo}@rede.test",
            perfil = "AdminCliente",
            vinculos = new[] { new { clienteId = M.A1.Id, unidadeId = M.A1.Unidade1 } },
        })).Http);
        var meu = await CriarDesenhadoAsync(admin);
        var minha = await EnviarImagemAsync(admin, meu);
        var adminDoB = fabrica.Como(M.B.Admin.Http);
        var doB = await CriarDesenhadoAsync(adminDoB);
        var dele = await EnviarImagemAsync(adminDoB, doB);

        (string Metodo, string Rota, Func<HttpContent?> Corpo)[] rotas =
        [
            ("GET", "/desenho/imagens", () => null),
            ("POST", "/desenho/imagens", () => Png(Imagens.Png(4, 4))),
            ("GET", "/desenho/imagens/{0}", () => null),
            ("DELETE", "/desenho/imagens/{0}", () => null),
        ];

        foreach (var (metodo, rota, corpo) in rotas)
        {
            await admin.Enviar(metodo, $"/templates/{doB}{string.Format(rota, dele)}", corpo()).Json(404);
            await leitor.Enviar(metodo, $"/templates/{meu}{string.Format(rota, minha)}", corpo()).Json(403);
            if (metodo != "GET")
            {
                await operador.Enviar(metodo, $"/templates/{meu}{string.Format(rota, minha)}", corpo()).Json(403);
                await restrito.Enviar(metodo, $"/templates/{meu}{string.Format(rota, minha)}", corpo()).Json(403);
            }
            else
            {
                using var resposta = await operador.Enviar(metodo, $"/templates/{meu}{string.Format(rota, minha)}");
                Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            }
        }

        // A imagem de um template não se alcança por outro.
        var outro = await CriarDesenhadoAsync(admin, 41);
        await admin.Enviar("GET", $"/templates/{outro}/desenho/imagens/{minha}").Json(404);
        await admin.Enviar("DELETE", $"/templates/{outro}/desenho/imagens/{minha}").Json(404);
        Assert.Single((await adminDoB.Enviar("GET", $"/templates/{doB}/desenho/imagens").Json(200)).EnumerateArray());
    }
}
