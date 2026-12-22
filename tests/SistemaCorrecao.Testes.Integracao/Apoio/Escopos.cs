using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Testes.Integracao.Apoio;

/// <summary>Atalhos para os testes dos módulos: trocar portas, semear dados e enfileirar jobs.</summary>
public static class Escopos
{
    /// <summary>
    /// API com serviços trocados (ex.: a porta de outro módulo por um falso). Com <paramref name="comJobs"/>,
    /// executa os jobs numa fila própria, sem disputar com as demais fábricas.
    /// </summary>
    public static WebApplicationFactory<Program> FabricaCom(
        this ApiFixture api, Action<IServiceCollection> trocar, bool comJobs = false)
        => api.CriarFabrica(comJobs
                ? new() { ["Jobs:Servidor"] = "true", ["Jobs:Fila"] = $"teste-{Guid.NewGuid():N}" }
                : null)
            .WithWebHostBuilder(b => b.ConfigureTestServices(trocar));

    /// <summary>O mesmo usuário da <paramref name="http"/> do teste, falando com outra fábrica.</summary>
    public static HttpClient Como(this WebApplicationFactory<Program> fabrica, HttpClient http)
    {
        var novo = fabrica.CreateClient();
        novo.DefaultRequestHeaders.Authorization = http.DefaultRequestHeaders.Authorization;
        return novo;
    }

    /// <summary>
    /// Escopo de DI já no cliente, como numa requisição: para gravar dados pelo <see cref="AppDbContext"/>
    /// ou chamar um serviço, uma porta ou o <c>IFilaJobs</c>. Ids internos: <c>ContextoAtual.TenantId</c>.
    /// </summary>
    public static async Task<AsyncServiceScope> EscopoDoClienteAsync(
        this WebApplicationFactory<Program> fabrica, Conta conta, ClienteDeTeste cliente, string? unidadeId = null)
    {
        var ct = TestContext.Current.CancellationToken;
        var escopo = fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var usuario = await db.Usuarios.AsNoTracking().SingleAsync(u => u.PublicId == Guid.Parse(conta.Id), ct);
        var tenant = await db.Clientes.AsNoTracking()
            .Where(c => c.PublicId == Guid.Parse(cliente.Id))
            .Select(c => c.Id)
            .SingleAsync(ct);
        var contexto = escopo.ServiceProvider.GetRequiredService<ContextoAtual>();
        var atual = new UsuarioAtual(usuario.Id, usuario.PublicId, usuario.Perfil, usuario.EmpresaId, string.Empty);
        contexto.Definir(atual, tenant);
        if (unidadeId is not null)
        {
            var unidade = await db.Set<UnidadeEscolar>()
                .Where(u => u.PublicId == Guid.Parse(unidadeId))
                .Select(u => u.Id)
                .SingleAsync(ct);
            contexto.Definir(atual, tenant, unidade);
        }

        return escopo;
    }
}
