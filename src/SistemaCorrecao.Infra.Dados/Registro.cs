using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Persistencia;

namespace SistemaCorrecao.Infra.Dados;

public static class RegistroDados
{
    /// <summary>Versão mínima suportada do PostgreSQL; o SQL gerado não usa recursos mais novos.</summary>
    private static readonly Version VersaoServidor = new(16, 0);

    public static IServiceCollection AdicionarDados(this IServiceCollection services, Func<IServiceProvider, string> stringDeConexao)
    {
        services.AddScoped<InterceptorTenantEAuditoria>();
        services.AddDbContext<AppDbContext>((provedor, opcoes) => Configurar(opcoes, stringDeConexao(provedor))
            .AddInterceptors(provedor.GetRequiredService<InterceptorTenantEAuditoria>()));
        services.AddScoped<IUnidadeDeTrabalho, UnidadeDeTrabalho>();
        services.AddScoped<ISequenciaTenant, SequenciaTenant>();
        services.AddScoped<IClienteAtual, ClienteAtual>();
        services.AddScoped<IVerificadorDeBanco, VerificadorDeBanco>();
        services.AddSingleton<IRegistroAuditoria, RegistroAuditoria>();
        return services;
    }

    internal static DbContextOptionsBuilder Configurar(DbContextOptionsBuilder opcoes, string stringDeConexao)
        => opcoes
            .UseNpgsql(stringDeConexao, o => o.SetPostgresVersion(VersaoServidor))
            .UseSnakeCaseNamingConvention();
}

/// <summary>Usado só pela ferramenta <c>dotnet ef</c>.</summary>
public sealed class AppDbContextDesignFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var conexao = Environment.GetEnvironmentVariable("ConnectionStrings__Principal")
            ?? "Host=localhost;Port=5432;Database=sistema_correcao;Username=postgres;Password=dev-apenas";
        var opcoes = new DbContextOptionsBuilder<AppDbContext>();
        RegistroDados.Configurar(opcoes, conexao);
        return new AppDbContext(opcoes.Options, new ContextoAtual());
    }
}
