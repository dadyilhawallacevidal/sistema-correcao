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
        // O conjunto de outro município é importado por quem administra a empresa.
        var http = fabrica.Como(await M.AdminEmpresaEmAsync(M.X, M.A1.Id));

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

    [Fact]
    public async Task Master_enviado_depois_da_carga_sem_master_aparece_na_previa()
    {
        await using var fabrica = Fabrica();
        var http = fabrica.Como(await M.AdminEmpresaEmAsync(M.X, M.A1.Id));
        await http.Enviar("POST", "/templates/carga-inicial", new { conjunto = "semed-manaus" }).Json(200);
        var id = (await http.Enviar("GET", "/templates?tamanho=100").Json(200)).Em("itens").EnumerateArray()
            .Single(t => t.Em("codigoQr").GetInt32() == 32).Texto("id");
        var previa = $"/templates/{id}/layouts/1/previa";
        // Sobre a referência, e guardada.
        Assert.False(await TemMarcaAsync(http, previa));

        await http.Enviar("PUT", $"/templates/{id}/master", Png(MasterMarcado())).Json(200);

        Assert.True(await TemMarcaAsync(http, previa));
    }

    [Theory]
    [InlineData("seduc-pa", 4)]
    [InlineData("saquarema", 4)]
    [InlineData("boavista", 3)]
    [InlineData("sjm", 3)]
    public async Task Cada_conjunto_embutido_e_importado(string conjunto, int quantos)
    {
        var admin = await M.AdminEmpresaEmAsync(M.Y, M.B.Id);

        var carga = await admin.Enviar("POST", "/templates/carga-inicial", new { conjunto }).Json(200);

        Assert.Equal(quantos, carga.Em("criados").GetInt32());
    }

    [Fact]
    public async Task AdminCliente_so_importa_o_conjunto_do_proprio_municipio()
    {
        const string rota = "/templates/carga-inicial";

        var erro = await M.A1.Admin.Http.Enviar("POST", rota, new { conjunto = "semed-manaus" }).Json(403);
        Assert.Equal("acesso-negado", erro.Texto("codigo"));
        Assert.Equal(0, (await M.A1.Admin.Http.Enviar("GET", "/templates").Json(200)).Em("total").GetInt32());

        // O próprio nome passa pela permissão (aqui não há layouts embutidos com ele).
        await M.A1.Admin.Http.Enviar("POST", rota, new { conjunto = M.A1.Slug }).Json(400);
    }
}
