using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Jobs.Application;
using SistemaCorrecao.Jobs.Contracts;
using SistemaCorrecao.Jobs.Domain;

namespace SistemaCorrecao.Jobs.Infra;

public static class RegistroJobs
{
    public static IServiceCollection AddJobsModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddScoped<IJobRepositorio, JobRepositorio>();
        services.AddScoped<IJobService, JobService>();
        services.AddSingleton<IValidator<FiltroJobsRequest>, FiltroJobsRequestValidator>();
        return services;
    }
}
