using Hangfire;
using Hangfire.States;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Jobs.Domain;

namespace SistemaCorrecao.Infra.Jobs;

/// <summary>
/// O único método que o Hangfire conhece. Abre o contexto do cliente, roda o handler do tipo e mantém o
/// estado do job (2.4); as tentativas são contadas aqui, não pelo Hangfire.
/// </summary>
public sealed class ExecutorDeJob(
    IServiceProvider provedor,
    AppDbContext db,
    ContextoAtual contexto,
    IEnumerable<DefinicaoDeJob> definicoes,
    IBackgroundJobClient cliente,
    IOptions<OpcoesJobs> opcoes,
    TimeProvider relogio,
    ILogger<ExecutorDeJob> log)
{
    private const string FalhaInesperada = "Falha inesperada ao executar o job.";

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    [Queue("{0}")]
    // Falha do handler é tratada aqui dentro; o retry do Hangfire cobre só a infraestrutura (banco fora, etc.).
    [AutomaticRetry(Attempts = 5)]
    public async Task ExecutarAsync(string fila, long tenantId, long jobId, CancellationToken ct)
    {
        contexto.Definir(new UsuarioAtual(0, Guid.Empty, Perfil.Leitor, null, string.Empty), tenantId);

        var job = await db.Set<Job>().FirstOrDefaultAsync(j => j.Id == jobId, ct);
        // Entrega repetida ou de um job já resolvido.
        if (job is null || job.Terminado)
        {
            return;
        }

        if (job.Tentativas >= Job.TentativasMaximas)
        {
            // O processo morreu em todas as tentativas.
            await RestaurarContextoAsync(job, ct);
            await FalharAsync(job, FalhaInesperada, ct);
            return;
        }

        await RestaurarContextoAsync(job, ct);
        job.Iniciar(Agora);
        await db.SaveChangesAsync(ct);

        var execucao = new ContextoDeJob(db, job.Id, job.PublicId, job.Tentativas);
        try
        {
            var definicao = definicoes.LastOrDefault(d => d.Tipo == job.Tipo)
                ?? throw new FalhaPermanenteException($"Não há quem execute jobs do tipo {job.Tipo}.");
            var parametros = job.Parametros;
            db.ChangeTracker.Clear();

            await definicao.Executar(provedor, parametros, execucao, ct);

            // Esperando os filhos, o último deles conclui; regravar aqui apagaria a contagem.
            if (execucao.EsperaFilhos && await db.Set<Job>().AnyAsync(j => j.Id == jobId && j.Processados < j.Total, ct))
            {
                return;
            }

            job = await RecarregarAsync(jobId, ct);
            if (!job.Terminado)
            {
                job.Concluir(Agora);
            }

            await EncerrarAsync(job, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Servidor parando: o Hangfire entrega de novo quando voltar.
            throw;
        }
        catch (Exception erro)
        {
            log.LogError(erro, "Job {Tipo} {JobId} falhou na tentativa {Tentativa}", job.Tipo, job.PublicId, job.Tentativas);
            job = await RecarregarAsync(jobId, ct);

            var permanente = erro is ErroAplicacaoException or FalhaPermanenteException or InvalidDataException;
            var mensagem = erro switch
            {
                ErroAplicacaoException aplicacao => aplicacao.Detalhe ?? aplicacao.Titulo,
                FalhaPermanenteException => erro.Message,
                _ => FalhaInesperada,
            };

            if (permanente || job.Tentativas >= Job.TentativasMaximas)
            {
                await FalharAsync(job, mensagem, ct);
            }
            else
            {
                job.Repetir(mensagem);
                await db.SaveChangesAsync(ct);
                Reagendar(fila, tenantId, job);
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private async Task FalharAsync(Job job, string mensagem, CancellationToken ct)
    {
        var (id, publicId, tipo, parametros, tentativas) = (job.Id, job.PublicId, job.Tipo, job.Parametros, job.Tentativas);
        db.ChangeTracker.Clear();
        try
        {
            if (definicoes.LastOrDefault(d => d.Tipo == tipo) is { } definicao)
            {
                await definicao.AoFalhar(provedor, parametros, new ContextoDeJob(db, id, publicId, tentativas), ct);
            }
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            log.LogError(erro, "O tratamento da falha do job {Tipo} {JobId} também falhou", tipo, publicId);
        }

        job = await RecarregarAsync(id, ct);
        job.Falhar(mensagem, Agora);
        await EncerrarAsync(job, ct);
    }

    /// <summary>O que o handler deixou sem salvar não é gravado junto com o estado do job.</summary>
    private async Task<Job> RecarregarAsync(long jobId, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        return await db.Set<Job>().SingleAsync(j => j.Id == jobId, ct);
    }

    private async Task RestaurarContextoAsync(Job job, CancellationToken ct)
    {
        var usuario = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == job.CriadoPor, ct);
        if (usuario is not null)
        {
            contexto.Definir(
                new UsuarioAtual(usuario.Id, usuario.PublicId, usuario.Perfil, usuario.EmpresaId, string.Empty),
                job.TenantId,
                job.UnidadeId);
        }
    }

    private async Task EncerrarAsync(Job job, CancellationToken ct)
    {
        var contarNoPai = job.PaiId is not null && !job.ContadoNoPai;
        var falhou = job.Estado == EstadoJob.Falhou ? 1 : 0;
        var pai = job.PaiId;
        if (contarNoPai)
        {
            job.MarcarContadoNoPai();
        }

        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        await db.SaveChangesAsync(ct);
        if (contarNoPai)
        {
            var agora = Agora;
            // Atômico: filhos terminam em paralelo. O SET enxerga os valores anteriores da linha.
            await db.Set<Job>()
                .Where(p => p.Id == pai)
                .ExecuteUpdateAsync(
                    s => s
                        .SetProperty(p => p.Processados, p => p.Processados + 1)
                        .SetProperty(p => p.Falhas, p => p.Falhas + falhou)
                        .SetProperty(p => p.AtualizadoEm, agora)
                        .SetProperty(
                            p => p.ConcluidoEm,
                            p => p.Estado == EstadoJob.Processando && p.Processados + 1 >= p.Total ? agora : p.ConcluidoEm)
                        .SetProperty(
                            p => p.Estado,
                            p => p.Estado == EstadoJob.Processando && p.Processados + 1 >= p.Total ? EstadoJob.Concluido : p.Estado),
                    ct);
        }

        await transacao.CommitAsync(ct);
    }

    private void Reagendar(string fila, long tenantId, Job job)
    {
        var espera = TimeSpan.FromSeconds(opcoes.Value.EsperaDeTentativaSegundos * Math.Pow(4, job.Tentativas - 1));
        var id = job.Id;
        IState estado = espera > TimeSpan.Zero ? new ScheduledState(espera) : new EnqueuedState(fila);
        job.Entregue(cliente.Create<ExecutorDeJob>(x => x.ExecutarAsync(fila, tenantId, id, CancellationToken.None), estado));
    }
}

internal sealed class ContextoDeJob(AppDbContext db, long id, Guid publicId, int tentativa) : IContextoJob
{
    public Guid JobId => publicId;

    public int Tentativa => tentativa;

    public bool EsperaFilhos { get; private set; }

    public void AguardarFilhos() => EsperaFilhos = true;

    public Task DefinirTotalAsync(int total, CancellationToken ct)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(total);
        return db.Set<Job>()
            .Where(j => j.Id == id)
            .ExecuteUpdateAsync(
                s => s.SetProperty(j => j.Total, total).SetProperty(j => j.Processados, 0).SetProperty(j => j.Falhas, 0), ct);
    }

    public Task AvancarAsync(int processados, int falhas, CancellationToken ct)
        => db.Set<Job>()
            .Where(j => j.Id == id)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(j => j.Processados, j => j.Processados + processados)
                    .SetProperty(j => j.Falhas, j => j.Falhas + falhas),
                ct);
}
