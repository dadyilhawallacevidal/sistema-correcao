using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Resultados.Application.Jobs;
using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Application.Validators;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;
using SistemaCorrecao.Resultados.Infra.Repositorios;

namespace SistemaCorrecao.Resultados.Infra;

public static class RegistroResultados
{
    public static IServiceCollection AddResultadosModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddScoped<IResultadoRepositorio, ResultadoRepositorio>();
        services.AddScoped<IPedidoDeCorrecaoRepositorio, PedidoDeCorrecaoRepositorio>();

        services.AddScoped<IParticipantesDoSimulado, ParticipantesDoSimulado>();
        services.AddScoped<IApuracaoDeResultados, ApuracaoService>();
        services.AddScoped<IResultadoService, ResultadoService>();
        services.AddScoped<IExportacaoDeResultados, ExportacaoDeResultados>();

        services.AddSingleton<IValidator<FiltroResultadosRequest>, FiltroResultadosRequestValidator>();
        services.AddSingleton<IValidator<FiltroResumoTurmasRequest>, FiltroResumoTurmasRequestValidator>();
        services.AddSingleton<IValidator<FiltroResumoUnidadesRequest>, FiltroResumoUnidadesRequestValidator>();

        services.AdicionarJob<CorrigirSimuladoParametros, CorrigirSimuladoJob>(TipoJob.CorrigirSimulado);

        // Porta consumida por Leitura e Avaliações.
        services.AddScoped<ICorrecao, CorrecaoService>();
        return services;
    }
}
