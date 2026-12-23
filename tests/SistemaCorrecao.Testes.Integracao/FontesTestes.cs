namespace SistemaCorrecao.Testes.Integracao;

/// <summary><c>GET /fontes/{arquivo}.ttf</c>: os mesmos arquivos do desenhista, para o editor (FR-003).</summary>
public sealed class FontesTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("DejaVuSans.ttf")]
    [InlineData("LiberationMono-BoldItalic.ttf")]
    public async Task Arquivo_da_lista_e_entregue_sem_autenticacao(string arquivo)
    {
        using var resposta = await Api.Fabrica.CreateClient().GetAsync($"/fontes/{arquivo}", Ct);

        Assert.Equal(200, (int)resposta.StatusCode);
        Assert.Equal("font/ttf", resposta.Content.Headers.ContentType!.MediaType);
        var bytes = await resposta.Content.ReadAsByteArrayAsync(Ct);
        // Assinatura de um TrueType (versão 1.0 do sfnt).
        Assert.Equal([0, 1, 0, 0], bytes.Take(4));
    }

    [Theory]
    [InlineData("/fontes/DejaVuSansCondensed.ttf")]
    [InlineData("/fontes/Outra.ttf")]
    [InlineData("/fontes/dejavusans.ttf")]
    [InlineData("/fontes/..%2Fappsettings.json")]
    [InlineData("/fontes/%2e%2e/%2e%2e/etc/passwd")]
    public async Task Outro_nome_e_nao_encontrado(string caminho)
    {
        using var resposta = await Api.Fabrica.CreateClient().GetAsync(caminho, Ct);

        Assert.Equal(404, (int)resposta.StatusCode);
    }
}
