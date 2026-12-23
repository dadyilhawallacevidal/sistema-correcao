using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Compartilhado.Jobs;

/// <summary>Trabalhos do piloto (contrato, 1.6).</summary>
public enum TipoJob
{
    ValidarImportacao,
    ImportarAlunos,
    ExtrairLayout,
    GerarCartoes,
    GerarListaPresenca,
    ProcessarLote,
    LerCartao,
    CorrigirSimulado,
    RenderizarDesenho,
}

public enum EstadoJob
{
    NaFila,
    Processando,
    Concluido,
    Falhou,
}

/// <summary>Um job a enfileirar.</summary>
/// <param name="Tipo">Qual handler roda.</param>
/// <param name="ReferenciaTipo">O que o job processa (ex.: <c>Lote</c>, <c>Simulado</c>).</param>
/// <param name="ReferenciaId">Id público do que o job processa.</param>
/// <param name="Parametros">Dados do handler, gravados em JSON. Só ids e opções: nunca resposta, gabarito ou dado pessoal.</param>
public sealed record NovoJob<TParametros>(TipoJob Tipo, string ReferenciaTipo, Guid ReferenciaId, TParametros Parametros)
    where TParametros : class
{
    /// <summary>Job que espera este (ver <see cref="IContextoJob.AguardarFilhos"/>).</summary>
    public Guid? PaiId { get; init; }

    /// <summary>Devolve o job igual (tipo, referência e parâmetros) que ainda está na fila, em vez de criar outro.</summary>
    public bool ReaproveitarNaFila { get; init; }
}

/// <summary>
/// Trabalho em segundo plano. Roda com o cliente, o usuário e a unidade de quem enfileirou já no
/// <c>IContextoAtual</c>, num escopo de DI próprio. Tem de ser idempotente: pode rodar de novo.
/// </summary>
/// <remarks>
/// Falha permanente (não repete): <see cref="Erros.ErroAplicacaoException"/>, <see cref="FalhaPermanenteException"/>
/// ou <see cref="InvalidDataException"/>. Qualquer outra exceção é transitória: até 3 tentativas.
/// </remarks>
public interface IJob<in TParametros>
    where TParametros : class
{
    Task ExecutarAsync(TParametros parametros, IContextoJob contexto, CancellationToken ct);
}

/// <summary>
/// Handler que precisa reagir quando o job termina em <c>Falhou</c> (ex.: marcar a importação, o layout ou o
/// cartão). Roda no mesmo contexto; o que ele não salvar se perde, e uma exceção aqui só vai para o log.
/// </summary>
public interface IJobComFalha<in TParametros> : IJob<TParametros>
    where TParametros : class
{
    Task AoFalharAsync(TParametros parametros, IContextoJob contexto, CancellationToken ct);
}

/// <summary>Progresso do job em execução.</summary>
public interface IContextoJob
{
    Guid JobId { get; }

    /// <summary>1 na primeira execução.</summary>
    int Tentativa { get; }

    /// <summary>Total de itens; zera os contadores.</summary>
    Task DefinirTotalAsync(int total, CancellationToken ct);

    /// <summary>Soma itens terminados (<paramref name="falhas"/> é a parte deles que falhou).</summary>
    Task AvancarAsync(int processados, int falhas, CancellationToken ct);

    /// <summary>
    /// O job continua <c>Processando</c> ao terminar e conclui quando os filhos (enfileirados com
    /// <see cref="NovoJob{TParametros}.PaiId"/> = <see cref="JobId"/>) somarem o total. Cada filho conta um item
    /// ao concluir ou falhar de vez; não chame <see cref="AvancarAsync"/> para eles.
    /// </summary>
    void AguardarFilhos();
}

/// <summary>Erro que não adianta repetir; a mensagem vai para o campo <c>erro</c> do job (sem dado pessoal).</summary>
public sealed class FalhaPermanenteException(string message) : Exception(message);

public interface IFilaJobs
{
    /// <summary>
    /// Grava o job e o entrega ao servidor. Salva o que estiver pendente no contexto de dados e não pode
    /// ser chamado dentro de uma transação (o servidor começaria antes do commit): salve primeiro, enfileire depois.
    /// </summary>
    Task<Guid> EnfileirarAsync<TParametros>(NovoJob<TParametros> job, CancellationToken ct)
        where TParametros : class;

    /// <summary>Volta para a fila um job <c>Falhou</c>, ou <c>Concluido</c> com falhas; 409 <c>estado-invalido</c> nos demais.</summary>
    Task ReprocessarAsync(Guid jobId, CancellationToken ct);
}

/// <summary>
/// Manutenção que roda uma vez por dia para cada cliente, sem ninguém pedir: já no <c>IContextoAtual</c> do
/// cliente, sem usuário e sem unidade, num escopo de DI próprio. Tem de ser idempotente. Não vira linha em
/// <c>job</c>.
/// </summary>
public interface ITarefaDiaria
{
    Task ExecutarAsync(CancellationToken ct);
}

/// <summary>Registro de um tipo de job: quem executa e o perfil mínimo para reprocessar.</summary>
public sealed record DefinicaoDeJob(
    TipoJob Tipo,
    Perfil PerfilParaReprocessar,
    Func<IServiceProvider, string, IContextoJob, CancellationToken, Task> Executar,
    Func<IServiceProvider, string, IContextoJob, CancellationToken, Task> AoFalhar)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
}

public static class RegistroDeJobs
{
    /// <summary>Liga um <see cref="TipoJob"/> ao handler. Registro repetido: vale o último.</summary>
    /// <param name="services">Coleção de serviços.</param>
    /// <param name="tipo">Tipo do job.</param>
    /// <param name="perfilParaReprocessar">Perfil da ação que origina o job (contrato, item 77).</param>
    public static IServiceCollection AdicionarJob<TParametros, TJob>(
        this IServiceCollection services, TipoJob tipo, Perfil perfilParaReprocessar = Perfil.Operador)
        where TParametros : class
        where TJob : class, IJob<TParametros>
    {
        services.AddScoped<TJob>();
        services.AddSingleton(new DefinicaoDeJob(
            tipo,
            perfilParaReprocessar,
            (provedor, parametros, contexto, ct)
                => provedor.GetRequiredService<TJob>().ExecutarAsync(Ler<TParametros>(parametros), contexto, ct),
            (provedor, parametros, contexto, ct) => provedor.GetRequiredService<TJob>() is IJobComFalha<TParametros> handler
                ? handler.AoFalharAsync(Ler<TParametros>(parametros), contexto, ct)
                : Task.CompletedTask));
        return services;
    }

    /// <summary>Acrescenta uma tarefa à rodada diária (ver <see cref="ITarefaDiaria"/>).</summary>
    public static IServiceCollection AdicionarTarefaDiaria<TTarefa>(this IServiceCollection services)
        where TTarefa : class, ITarefaDiaria
        => services.AddScoped<ITarefaDiaria, TTarefa>();

    private static TParametros Ler<TParametros>(string parametros)
        where TParametros : class
        => JsonSerializer.Deserialize<TParametros>(parametros, DefinicaoDeJob.Json)
            ?? throw new FalhaPermanenteException("Parâmetros do job ausentes.");
}
