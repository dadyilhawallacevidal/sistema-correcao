namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Do desenho à leitura, sem portas falsas: o cartão criado no sistema é impresso, preenchido e lido (US1.6).</summary>
public sealed class DesenhoDePontaAPontaTestes(ApiFixture api) : TesteDePontaAPonta(api)
{
    private const string Matricula = "2027009001";

    /// <summary>
    /// Com os adornos de um cartão completo e só com a moldura e a linha do desenho novo do editor, que precisam bastar
    /// para o alinhamento (sem elas, este mesmo cartão é lido deslocado).
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Cartao_desenhado_e_publicado_e_lido_sem_divergencia(bool soComAEstruturaDoDesenhoNovo)
    {
        var desenho = soComAEstruturaDoDesenhoNovo
            ? Desenhos.Documento([
                Desenhos.QrDoDesenhoNovo(), .. Desenhos.Campos(), Desenhos.Grade(), Desenhos.Flags(),
                .. Desenhos.EstruturaDoDesenhoNovo()])
            : Desenhos.Padrao(Desenhos.Adornos());
        await using var fabrica = Api.CriarFabrica(new()
        {
            ["Jobs:Servidor"] = "true", ["Jobs:Fila"] = $"ponta-{Guid.NewGuid():N}",
        });
        var gestor = fabrica.Como(M.A1.Admin.Http);

        // Desenhar, gerar, publicar e ativar.
        var template = await CriarDesenhadoAsync(gestor);
        await SalvarAsync(gestor, template, 0, desenho);
        await RenderizarAsync(gestor, template, 1);
        var versao = await gestor.Enviar("GET", $"/templates/{template}/layouts/1").Json(200);
        Assert.Empty(versao.Em("avisos").EnumerateArray());
        await gestor.Enviar("POST", $"/templates/{template}/layouts/1/publicar").Json(200);
        await gestor.Enviar("POST", $"/templates/{template}/ativar").Json(200);

        await LerCartaoPreenchidoAsync(gestor, template, 1, Matricula);
    }

    /// <summary>US4: o desenho convertido de um layout da carga inicial publica sem edição.</summary>
    [Fact]
    public async Task Template_da_carga_inicial_importado_publica_sem_edicao()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(await M.AdminEmpresaEmAsync(M.X, M.A1.Id));
        await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "semed-manaus" }).Json(200);
        var origem = (await http.Enviar("GET", "/templates?tamanho=100").Json(200)).Em("itens").EnumerateArray()
            .Single(t => t.Em("codigoQr").GetInt32() == 32).Texto("id");
        var id = (await http.Enviar("POST", "/templates", new
        {
            tipo = "Prova", codigoQr = 90, nome = "Importado", qtdQuestoes = Embutido.Questoes.Count,
            qtdAlternativas = 4, origemMaster = "Desenho", qtdFlags = Embutido.Flags.Count,
            qtdCodigoDeficiencia = Embutido.CodigoDeficiencia.Count,
        }).Json(201)).Texto("id");

        var importado = await http
            .Enviar("POST", $"/templates/{id}/desenho/importar-de/{origem}", new { revisao = 0 }).Json(200);
        Assert.Empty(importado.Em("problemas").EnumerateArray());
        await RenderizarAsync(http, id, 1);

        var versao = await http.Enviar("GET", $"/templates/{id}/layouts/1").Json(200);
        Assert.DoesNotContain("alinhamento-fraco", Codigos(versao, "avisos"));
        await http.Enviar("POST", $"/templates/{id}/layouts/1/publicar").Json(200);
    }
}
