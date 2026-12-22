using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Segunda barreira do isolamento: filtro global, interceptor e restrições do banco.</summary>
public sealed class BancoTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Acesso(AsyncServiceScope Escopo, AppDbContext Banco) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Escopo.DisposeAsync();
    }

    private async Task<Acesso> AbrirAsync(string? clientePublicId)
    {
        var escopo = Api.Fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        if (clientePublicId is not null)
        {
            var id = await IdDoClienteAsync(banco, clientePublicId);
            escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
                .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.AdminGeral, null, string.Empty), id);
        }

        return new Acesso(escopo, banco);
    }

    private static Task<long> IdDoClienteAsync(AppDbContext banco, string publicId)
        => banco.Clientes.Where(c => c.PublicId == Guid.Parse(publicId)).Select(c => c.Id).SingleAsync(Ct);

    [Fact]
    public async Task Filtro_global_mostra_so_o_tenant_do_contexto()
    {
        await using var semTenant = await AbrirAsync(null);
        await using var noA1 = await AbrirAsync(M.A1.Id);

        Assert.Empty(await semTenant.Banco.Unidades.ToListAsync(Ct));
        var visiveis = await noA1.Banco.Unidades.Select(u => u.PublicId).ToListAsync(Ct);
        Assert.Equal([M.A1.Unidade1, M.A1.Unidade2], visiveis.Select(g => g.ToString()).Order());
    }

    [Fact]
    public async Task Interceptor_preenche_o_tenant_e_recusa_linha_de_outro()
    {
        await using var noA1 = await AbrirAsync(M.A1.Id);
        var a1 = await IdDoClienteAsync(noA1.Banco, M.A1.Id);
        var b = await IdDoClienteAsync(noA1.Banco, M.B.Id);

        var nova = new UnidadeEscolar(0, "Sem tenant informado", null, null);
        noA1.Banco.Unidades.Add(nova);
        await noA1.Banco.SaveChangesAsync(Ct);
        Assert.Equal(a1, nova.TenantId);
        Assert.NotEqual(default, nova.CriadoEm);

        noA1.Banco.Unidades.Add(new UnidadeEscolar(b, "Plantada em B", null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => noA1.Banco.SaveChangesAsync(Ct));
        noA1.Banco.ChangeTracker.Clear();

        var deB = await noA1.Banco.Unidades.IgnoreQueryFilters()
            .FirstAsync(u => u.PublicId == Guid.Parse(M.B.Unidade1), Ct);
        deB.Desativar();
        await Assert.ThrowsAsync<InvalidOperationException>(() => noA1.Banco.SaveChangesAsync(Ct));
        noA1.Banco.ChangeTracker.Clear();

        noA1.Banco.Unidades.Remove(deB);
        await Assert.ThrowsAsync<InvalidOperationException>(() => noA1.Banco.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Interceptor_recusa_gravar_dado_de_cliente_sem_tenant()
    {
        await using var semTenant = await AbrirAsync(null);

        semTenant.Banco.Unidades.Add(new UnidadeEscolar(1, "Sem contexto", null, null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => semTenant.Banco.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Banco_recusa_vinculo_com_unidade_de_outro_cliente()
    {
        await using var acesso = await AbrirAsync(null);
        var a1 = await IdDoClienteAsync(acesso.Banco, M.A1.Id);
        var usuario = await acesso.Banco.Usuarios.Where(u => u.PublicId == Guid.Parse(M.Restrito.Id)).Select(u => u.Id).SingleAsync(Ct);
        var unidadeDeB = await acesso.Banco.Unidades.IgnoreQueryFilters()
            .Where(u => u.PublicId == Guid.Parse(M.B.Unidade1)).Select(u => u.Id).SingleAsync(Ct);

        var vinculo = await acesso.Banco.Vinculos.SingleAsync(v => v.UsuarioId == usuario && v.ClienteId == a1, Ct);
        vinculo.DefinirUnidade(unidadeDeB);

        await Assert.ThrowsAsync<DbUpdateException>(() => acesso.Banco.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task Todo_dado_de_cliente_tem_filtro_e_toda_tabela_tem_chave()
    {
        await using var acesso = await AbrirAsync(null);
        var tipos = acesso.Banco.Model.GetEntityTypes().ToList();

        Assert.All(tipos, t => Assert.NotNull(t.FindPrimaryKey()));
        Assert.All(
            tipos.Where(t => typeof(IDeTenant).IsAssignableFrom(t.ClrType)),
            t => Assert.NotNull(t.FindDeclaredQueryFilter(AppDbContext.FiltroDeTenant)));
        Assert.All(
            tipos.Where(t => t.GetProperties().Any(p => p.GetColumnName() == "tenant_id")),
            t => Assert.True(typeof(IDeTenant).IsAssignableFrom(t.ClrType), t.Name));
        Assert.False(acesso.Banco.Database.HasPendingModelChanges());
    }
}
