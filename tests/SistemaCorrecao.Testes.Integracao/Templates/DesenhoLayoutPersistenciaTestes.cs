using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Persistencia;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>O mapeamento do desenho e dos campos novos, ida e volta pelo PostgreSQL.</summary>
public sealed class DesenhoLayoutPersistenciaTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<AsyncServiceScope> NoClienteAsync(string? cliente = null)
    {
        var escopo = Api.Fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var publico = Guid.Parse(cliente ?? M.A1.Id);
        var id = await banco.Clientes.Where(c => c.PublicId == publico).Select(c => c.Id).SingleAsync(Ct);
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
            .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.AdminGeral, null, string.Empty), id);
        return escopo;
    }

    [Fact]
    public async Task Documento_revisao_e_campos_novos_voltam_como_foram_gravados()
    {
        var documento = new DocumentoDesenho(
            DocumentoDesenho.VersaoAtual,
            DocumentoDesenho.PaginaA4,
            new BolhaDoDesenho(30, 5),
            [
                new ElementoQr("qr", 100, 100, 540, 540),
                new ElementoTexto("t", 800, 100, 900, 130, "Título", 14, true, AlinhamentoDoTexto.Centro),
                new ElementoGradeDeQuestoes("g", 500, 1400, 2, 10, 1, 4, 90, 90, 900),
            ]);
        var aviso = new AvisoDeLayout("anel-nao-previsto", "Há algo no master que parece uma bolha.", null, 10, 20);
        long templateId;
        await using (var escopo = await NoClienteAsync())
        {
            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            var template = new Template(TipoTemplate.Prova, 987_001, "Desenhado na tela", 20, 4, "1.2");
            template.ConfigurarCartao(OrigemDoMaster.Desenho, qtdFlags: null, qtdCodigoDeficiencia: null, emUso: false);
            banco.Add(template);
            await banco.SaveChangesAsync(Ct);
            templateId = template.Id;

            var desenho = new DesenhoLayout(templateId);
            desenho.Substituir(documento, importado: true, importadoDeTemplateId: templateId, revisaoEsperada: 0);
            new DesenhoLayoutRepositorio(banco).Adicionar(desenho);
            var versao = VersaoLayout.Desenho(templateId, 1, "Primeira", new Area(100, 100, 540, 540), 1, importado: true);
            banco.Add(versao);
            await banco.SaveChangesAsync(Ct);
        }

        await using var leitura = await NoClienteAsync();
        var outro = leitura.ServiceProvider.GetRequiredService<AppDbContext>();
        var repositorio = new DesenhoLayoutRepositorio(outro);
        var lido = await repositorio.ObterAsync(templateId, Ct);

        Assert.NotNull(lido);
        Assert.Equal((1, DocumentoDesenho.VersaoAtual, true, (long?)templateId), (lido.Revisao, lido.VersaoEsquema, lido.Importado, lido.ImportadoDeTemplateId));
        Assert.Equal(EsquemaDoDesenho.Serializar(documento), EsquemaDoDesenho.Serializar(lido.Documento));
        Assert.Equal([templateId], await repositorio.ComDesenhoAsync([templateId, -1], Ct));

        var gravada = await outro.Set<VersaoLayout>().SingleAsync(l => l.TemplateId == templateId, Ct);
        Assert.Equal((true, (int?)1, OrigemLayout.Desenho), (gravada.Importado, gravada.DesenhoRevisao, gravada.Origem));
        Assert.Empty(gravada.Avisos);
        gravada.ConcluirExtracao(
            new ResumoLayout(2480, 3508, 20, 4, 4, 0, 0, new Area(100, 100, 540, 540)),
            new ArquivosDoLayout("l", "r", "h", "m"),
            await outro.Set<Template>().SingleAsync(t => t.Id == templateId, Ct),
            [aviso]);
        await outro.SaveChangesAsync(Ct);
        outro.ChangeTracker.Clear();

        var concluida = await outro.Set<VersaoLayout>().SingleAsync(l => l.TemplateId == templateId, Ct);
        Assert.Equal([aviso], concluida.Avisos);
        var template2 = await outro.Set<Template>().SingleAsync(t => t.Id == templateId, Ct);
        Assert.Equal((OrigemDoMaster.Desenho, (int?)null, (int?)0), (template2.OrigemMaster, template2.QtdFlags, template2.QtdCodigoDeficiencia));
    }

    [Fact]
    public async Task Outro_cliente_nao_le_o_desenho_e_o_banco_recusa_apontar_para_ele()
    {
        long templateDeA;
        await using (var escopo = await NoClienteAsync())
        {
            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            var template = new Template(TipoTemplate.Prova, 987_003, "Só do primeiro cliente", 20, 4, "1.2");
            banco.Add(template);
            await banco.SaveChangesAsync(Ct);
            templateDeA = template.Id;
            var desenho = new DesenhoLayout(templateDeA);
            desenho.Salvar(DocumentoDesenho.Vazio(), 0);
            banco.Add(desenho);
            await banco.SaveChangesAsync(Ct);
        }

        await using var doB = await NoClienteAsync(M.B.Id);
        var bancoB = doB.ServiceProvider.GetRequiredService<AppDbContext>();
        var repositorio = new DesenhoLayoutRepositorio(bancoB);
        Assert.Null(await repositorio.ObterAsync(templateDeA, Ct));
        Assert.Empty(await repositorio.ComDesenhoAsync([templateDeA], Ct));

        // Desenho do cliente B sobre o template do A.
        var alheio = new DesenhoLayout(templateDeA);
        alheio.Salvar(DocumentoDesenho.Vazio(), 0);
        bancoB.Add(alheio);
        await Assert.ThrowsAsync<DbUpdateException>(() => bancoB.SaveChangesAsync(Ct));
        bancoB.ChangeTracker.Clear();

        // Desenho do B que se diz importado do template do A.
        var proprio = new Template(TipoTemplate.Prova, 987_004, "Do segundo cliente", 20, 4, "1.2");
        bancoB.Add(proprio);
        await bancoB.SaveChangesAsync(Ct);
        var importado = new DesenhoLayout(proprio.Id);
        importado.Substituir(DocumentoDesenho.Vazio(), importado: true, importadoDeTemplateId: templateDeA, revisaoEsperada: 0);
        bancoB.Add(importado);
        await Assert.ThrowsAsync<DbUpdateException>(() => bancoB.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Gravacao_concorrente_do_desenho_vira_conflito()
    {
        long templateId;
        await using (var escopo = await NoClienteAsync())
        {
            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            var template = new Template(TipoTemplate.Prova, 987_002, "Concorrente", 20, 4, "1.2");
            banco.Add(template);
            await banco.SaveChangesAsync(Ct);
            templateId = template.Id;
            var desenho = new DesenhoLayout(templateId);
            desenho.Salvar(DocumentoDesenho.Vazio(), 0);
            banco.Add(desenho);
            await banco.SaveChangesAsync(Ct);
        }

        await using var um = await NoClienteAsync();
        await using var dois = await NoClienteAsync();
        var bancoUm = um.ServiceProvider.GetRequiredService<AppDbContext>();
        var bancoDois = dois.ServiceProvider.GetRequiredService<AppDbContext>();
        var deUm = await new DesenhoLayoutRepositorio(bancoUm).ObterAsync(templateId, Ct);
        var deDois = await new DesenhoLayoutRepositorio(bancoDois).ObterAsync(templateId, Ct);
        var novo = DocumentoDesenho.Vazio() with { Bolha = new BolhaDoDesenho(30, 5) };

        deUm!.Salvar(novo, 1);
        await bancoUm.SaveChangesAsync(Ct);
        deDois!.Salvar(novo, 1);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => bancoDois.SaveChangesAsync(Ct));
    }
}
