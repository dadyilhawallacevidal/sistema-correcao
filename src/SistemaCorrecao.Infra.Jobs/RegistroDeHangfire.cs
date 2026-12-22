using Hangfire;
using Hangfire.Dashboard;
using Hangfire.PostgreSql;
using Hangfire.PostgreSql.Factories;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Web;

namespace SistemaCorrecao.Infra.Jobs;

public static class RegistroDeHangfire
{
    /// <summary>Hangfire sobre o mesmo PostgreSQL (schema <c>hangfire</c>) e, se habilitado, o servidor.</summary>
    public static IServiceCollection AdicionarFilaDeJobs(
        this IServiceCollection services, IConfiguration configuracao, Func<IServiceProvider, string> stringDeConexao)
    {
        services.Configure<OpcoesJobs>(configuracao.GetSection(OpcoesJobs.Secao));

        // Registrado antes do AddHangfire: o armazenamento é do contêiner, não o estático global.
        services.AddSingleton<JobStorage>(provedor =>
        {
            var opcoes = provedor.GetRequiredService<IOptions<OpcoesJobs>>().Value;
            var armazenamento = new PostgreSqlStorageOptions
            {
                QueuePollInterval = TimeSpan.FromMilliseconds(opcoes.IntervaloDeConsultaMs),
                UseSlidingInvisibilityTimeout = true,
                InvisibilityTimeout = TimeSpan.FromMinutes(5),
            };
            return new PostgreSqlStorage(
                new NpgsqlConnectionFactory(stringDeConexao(provedor), armazenamento), armazenamento);
        });
        services.AddHangfire(h => h
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings());

        services.AddScoped<IFilaJobs, FilaJobs>();
        services.AddScoped<ExecutorDeJob>();
        services.AddScoped<ExecutorDeTarefasDiarias>();

        var configurado = configuracao.GetSection(OpcoesJobs.Secao).Get<OpcoesJobs>() ?? new OpcoesJobs();
        if (configurado.Servidor)
        {
            services.AddHostedService<AgendamentoDasTarefasDiarias>();
            services.AddHangfireServer((_, servidor) =>
            {
                servidor.Queues = [configurado.Fila];
                servidor.WorkerCount = configurado.Trabalhadores;
                servidor.SchedulePollingInterval = TimeSpan.FromMilliseconds(configurado.IntervaloDeConsultaMs);
            });
        }

        return services;
    }

    /// <summary>Painel em <c>/hangfire</c>, só para o AdminGeral (Bearer ou o cookie do painel).</summary>
    public static IEndpointConventionBuilder MapearPainelDeJobs(this IEndpointRouteBuilder rotas)
        => rotas.MapHangfireDashboard(PainelDeJobs.Caminho, new DashboardOptions
        {
            // A autorização é a da API (política abaixo); o filtro padrão do Hangfire liberaria só a máquina local.
            Authorization = Array.Empty<IDashboardAuthorizationFilter>(),
            DisplayStorageConnectionString = false,
        })
            .RequireAuthorization(Politicas.AdminGeral);
}
