using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Infra.Persistencia;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary><c>template_imagem</c> no PostgreSQL: unicidade no template e isolamento entre clientes.</summary>
public sealed class ImagemDeTemplatePersistenciaTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<AsyncServiceScope> NoClienteAsync(string cliente)
    {
        var escopo = Api.Fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var publico = Guid.Parse(cliente);
        var id = await banco.Clientes.Where(c => c.PublicId == publico).Select(c => c.Id).SingleAsync(Ct);
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
            .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.AdminGeral, null, string.Empty), id);
        return escopo;
    }

    private static async Task<long> CriarTemplateAsync(AppDbContext banco, int codigoQr)
    {
        var template = new Template(TipoTemplate.Prova, codigoQr, "Com imagens", 20, 4, "1.2");
        banco.Add(template);
        await banco.SaveChangesAsync(Ct);
        return template.Id;
    }

    [Fact]
    public async Task Imagem_volta_como_foi_gravada_e_o_imagemId_e_unico_no_template()
    {
        var imagemId = Guid.NewGuid();
        long primeiro, segundo;
        await using (var escopo = await NoClienteAsync(M.A1.Id))
        {
            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            primeiro = await CriarTemplateAsync(banco, 987_101);
            segundo = await CriarTemplateAsync(banco, 987_102);
            var repositorio = new ImagemDeTemplateRepositorio(banco);
            repositorio.Adicionar(new ImagemDeTemplate(primeiro, imagemId, 800, 400, 5123, recuperada: true));
            // A cópia leva o mesmo imagemId para outro template.
            repositorio.Adicionar(new ImagemDeTemplate(segundo, imagemId, 800, 400, 5123));
            await banco.SaveChangesAsync(Ct);
        }

        await using (var escopo = await NoClienteAsync(M.A1.Id))
        {
            var repositorio = new ImagemDeTemplateRepositorio(escopo.ServiceProvider.GetRequiredService<AppDbContext>());
            var lida = Assert.Single(await repositorio.ListarAsync(primeiro, Ct));
            Assert.Equal((imagemId, 800, 400, 5123L, true), (lida.ImagemId, lida.Largura, lida.Altura, lida.Bytes, lida.Recuperada));
            Assert.NotNull(await repositorio.ObterAsync(segundo, imagemId, Ct));

            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            banco.Add(new ImagemDeTemplate(primeiro, imagemId, 1, 1, 1));
            await Assert.ThrowsAsync<DbUpdateException>(() => banco.SaveChangesAsync(Ct));
        }
    }

    [Fact]
    public async Task Imagem_de_um_cliente_nao_aparece_para_outro()
    {
        var imagemId = Guid.NewGuid();
        long templateId;
        await using (var escopo = await NoClienteAsync(M.A1.Id))
        {
            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            templateId = await CriarTemplateAsync(banco, 987_103);
            new ImagemDeTemplateRepositorio(banco).Adicionar(new ImagemDeTemplate(templateId, imagemId, 10, 10, 100));
            await banco.SaveChangesAsync(Ct);
        }

        await using var outro = await NoClienteAsync(M.A2.Id);
        var repositorio = new ImagemDeTemplateRepositorio(outro.ServiceProvider.GetRequiredService<AppDbContext>());
        Assert.Empty(await repositorio.ListarAsync(templateId, Ct));
        Assert.Null(await repositorio.ObterAsync(templateId, imagemId, Ct));
    }
}
