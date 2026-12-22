using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Infra.Jobs;

/// <summary>Roda cada <see cref="ITarefaDiaria"/> em cada cliente, inclusive os inativos (minimização de dados).</summary>
public sealed class ExecutorDeTarefasDiarias(
    IServiceScopeFactory escopos,
    AppDbContext db,
    ILogger<ExecutorDeTarefasDiarias> log)
{
    public const string Id = "tarefas-diarias";

    [Queue("{0}")]
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecutarAsync(string fila, CancellationToken ct)
    {
        var clientes = await db.Clientes.AsNoTracking().OrderBy(c => c.Id).Select(c => c.Id).ToListAsync(ct);
        foreach (var cliente in clientes)
        {
            await using var escopo = escopos.CreateAsyncScope();
            escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
                .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.Leitor, null, string.Empty), cliente);
            foreach (var tarefa in escopo.ServiceProvider.GetServices<ITarefaDiaria>())
            {
                try
                {
                    await tarefa.ExecutarAsync(ct);
                }
                catch (Exception erro) when (erro is not OperationCanceledException)
                {
                    // Um cliente com problema não segura os outros; a rodada seguinte tenta de novo.
                    log.LogError(erro, "Tarefa diária {Tarefa} falhou no cliente {Cliente}", tarefa.GetType().Name, cliente);
                }
            }
        }
    }
}

/// <summary>Agenda a rodada diária no Hangfire ao subir um processo que executa jobs.</summary>
internal sealed class AgendamentoDasTarefasDiarias(
    IRecurringJobManager recorrentes,
    IOptions<OpcoesJobs> opcoes) : IHostedService
{
    /// <summary>06:00 UTC: madrugada no Brasil.</summary>
    private const int HoraUtc = 6;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var fila = opcoes.Value.Fila;
        recorrentes.AddOrUpdate<ExecutorDeTarefasDiarias>(
            ExecutorDeTarefasDiarias.Id,
            fila,
            x => x.ExecutarAsync(fila, CancellationToken.None),
            Cron.Daily(HoraUtc));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
