using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Templates;

public sealed class CargaInicialTestes(ApiFixture api) : TesteDeTemplates(api)
{
    [Fact]
    public async Task Importa_os_layouts_embutidos_uma_unica_vez_com_o_master_quando_houver()
    {
        var masters = Path.Combine(Api.PastaDeArquivos, $"masters-{M.Sufixo}");
        Directory.CreateDirectory(Path.Combine(masters, "semed-manaus"));
        await File.WriteAllBytesAsync(Path.Combine(masters, "semed-manaus", "32.png"), Master, Ct);
        await using var fabrica = Api.CriarFabrica(new() { ["CargaInicial:Masters"] = masters });
        var http = fabrica.Como(M.A1.Admin.Http);

        // O padrão é o conjunto com o nome do cliente, que aqui não existe.
        await http.Enviar("POST", "/templates/carga-inicial", new { }).Json(400);
        var carga = await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "semed-manaus" }).Json(200);

        Assert.Equal(7, carga.Em("criados").GetInt32());
        Assert.Equal(0, carga.Em("ignorados").GetInt32());
        Assert.Equal(
            [33, 34, 36, 37, 38, 39], carga.Em("semMaster").EnumerateArray().Select(c => c.GetInt32()));
        var lista = await http.Enviar("GET", "/templates?tamanho=100").Json(200);
        Assert.All(lista.Em("itens").EnumerateArray(), t =>
        {
            Assert.Equal("Ativo", t.Texto("situacao"));
            Assert.Equal(1, t.Em("versaoLayoutPublicada").GetInt32());
        });
        Assert.Equal(
            ["Prova", "Prova", "Prova", "Prova", "Qse", "Qse", "Discursivo"],
            lista.Em("itens").EnumerateArray().Select(t => t.Texto("tipo")));

        var qse = lista.Em("itens")[4].Texto("id");
        var layout = await http.Enviar("GET", $"/templates/{qse}/layouts/1").Json(200);
        Assert.Equal("CargaInicial", layout.Texto("origem"));
        Assert.Equal("Publicada", layout.Texto("situacao"));
        Assert.True(layout.Em("consistente").GetBoolean());
        // Sem master, a prévia sai sobre a referência ampliada.
        Assert.Equal((1240, 1754), await PngAsync(http, $"/templates/{qse}/layouts/1/previa"));

        var denovo = await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "semed-manaus" }).Json(200);
        Assert.Equal((0, 7), (denovo.Em("criados").GetInt32(), denovo.Em("ignorados").GetInt32()));
        // Idempotente por código do QR, também entre conjuntos: os quatro do seduc-pa já existem.
        var outro = await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "seduc-pa" }).Json(200);
        Assert.Equal((0, 4), (outro.Em("criados").GetInt32(), outro.Em("ignorados").GetInt32()));
        await using var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var porta = escopo.ServiceProvider.GetRequiredService<IConsultaTemplates>();
        var com = (await porta.TemplatePorCodigoQrAsync(32, Ct))!;
        Assert.True(com.TemMaster);
        var publicado = (await porta.LayoutAsync(com.LayoutPublicadoId!.Value, Ct))!;
        var carregado = fabrica.Services.GetRequiredService<ILayoutRepository>().Carregar(publicado.Chave);
        Assert.Equal(Embutido.Questoes.Count, carregado.Questoes.Count);
        Assert.Equal(Embutido.ReferenciaPng, carregado.ReferenciaPng);
    }

    [Theory]
    [InlineData("seduc-pa", 4)]
    [InlineData("saquarema", 4)]
    [InlineData("boavista", 3)]
    [InlineData("sjm", 3)]
    public async Task Cada_conjunto_embutido_e_importado(string conjunto, int quantos)
    {
        var carga = await M.B.Admin.Http.Enviar("POST", "/templates/carga-inicial", new { conjunto }).Json(200);

        Assert.Equal(quantos, carga.Em("criados").GetInt32());
    }
}
