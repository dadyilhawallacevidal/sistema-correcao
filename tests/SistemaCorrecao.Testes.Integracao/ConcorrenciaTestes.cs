using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Testes.Integracao.Cadastros;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Duas operações leem a mesma linha; a segunda a gravar recebe 409 em vez de sobrescrever a primeira.</summary>
public sealed class ConcorrenciaTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private Task<AsyncServiceScope> EscopoAsync() => Api.Fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);

    private static AppDbContext Banco(AsyncServiceScope escopo)
        => escopo.ServiceProvider.GetRequiredService<AppDbContext>();

    private async Task ExigirConflitoAsync<T>(
        Func<AppDbContext, Task<T>> carregar, Action<T> primeira, Action<T> segunda)
    {
        await using var um = await EscopoAsync();
        await using var outro = await EscopoAsync();
        var deUm = await carregar(Banco(um));
        var deOutro = await carregar(Banco(outro));

        primeira(deUm);
        await um.ServiceProvider.GetRequiredService<IUnidadeDeTrabalho>().SalvarAsync(Ct);
        segunda(deOutro);
        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => outro.ServiceProvider.GetRequiredService<IUnidadeDeTrabalho>().SalvarAsync(Ct));

        Assert.Equal((409, "conflito"), (erro.Status, erro.Codigo));
    }

    private async Task<(long Template, long Simulado)> SemearAsync()
    {
        await using var escopo = await EscopoAsync();
        var db = Banco(escopo);
        var tenant = escopo.ServiceProvider.GetRequiredService<IContextoAtual>().TenantId!.Value;
        var template = new Template(TipoTemplate.Prova, 90, "Concorrência", 1, 4, null);
        var simulado = new Simulado(tenant, 9001, "Concorrência", 2027, new(2027, 3, 1), new(2027, 3, 2));
        db.AddRange(template, simulado);
        await db.SaveChangesAsync(Ct);
        var prova = new Prova(tenant, simulado.Id);
        prova.Definir(template.Id, 4, [new DadosDaQuestao(1, 'A', "Matemática", null, null, false)]);
        db.Add(prova);
        db.Add(VersaoLayout.Extracao(template.Id, 1, "Primeira", new(0, 0, 10, 10)));
        await db.SaveChangesAsync(Ct);
        return (template.Id, simulado.Id);
    }

    [Fact]
    public async Task Simulado_nao_e_sobrescrito_por_quem_leu_antes()
    {
        var (_, id) = await SemearAsync();

        await ExigirConflitoAsync(
            db => db.Set<Simulado>().SingleAsync(s => s.Id == id, Ct),
            s => s.Transicionar(SituacaoSimulado.EmAplicacao),
            s => s.Excluir());
    }

    [Fact]
    public async Task Troca_de_turmas_tambem_conta_como_mudanca_do_simulado()
    {
        var (_, id) = await SemearAsync();
        var turmaUm = await M.A1.Admin.Http.CriarTurmaAsync(M.A1.Unidade1);
        long turma, unidade;
        await using (var escopo = await EscopoAsync())
        {
            var gravada = await Banco(escopo).Set<Turma>().SingleAsync(t => t.PublicId == Guid.Parse(turmaUm), Ct);
            (turma, unidade) = (gravada.Id, gravada.UnidadeId);
        }

        await ExigirConflitoAsync(
            db => db.Set<Simulado>().Include(s => s.Turmas).SingleAsync(s => s.Id == id, Ct),
            s => s.DefinirTurmas([(turma, unidade)]),
            s => s.Transicionar(SituacaoSimulado.EmAplicacao));
    }

    [Fact]
    public async Task Prova_nao_e_sobrescrita_mesmo_quando_so_as_questoes_mudam()
    {
        var (_, id) = await SemearAsync();

        static void Gabarito(Prova prova, char letra)
            => prova.AlterarQuestao(prova.Questao(1)!, prova.Questao(1)!.Dados with { Gabarito = letra }, false);

        await ExigirConflitoAsync(
            db => db.Set<Prova>().Include(p => p.Questoes).SingleAsync(p => p.SimuladoId == id, Ct),
            p => Gabarito(p, 'B'),
            p => Gabarito(p, 'C'));
    }

    [Fact]
    public async Task Template_e_versao_de_layout_nao_sao_sobrescritos()
    {
        var (id, _) = await SemearAsync();

        await ExigirConflitoAsync(
            db => db.Set<Template>().SingleAsync(t => t.Id == id, Ct),
            t => t.DefinirMaster("master-1", 10, 10, "a"),
            t => t.Arquivar());
        await ExigirConflitoAsync(
            db => db.Set<VersaoLayout>().SingleAsync(l => l.TemplateId == id, Ct),
            l => l.Falhar("primeira"),
            l => l.Falhar("segunda"));
    }
}
