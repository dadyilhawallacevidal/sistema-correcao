using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Tenancy.Application.Services;
using SistemaCorrecao.Tenancy.Application.Validators;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Infra;

public static class RegistroTenancy
{
    public static IServiceCollection AdicionarModuloTenancy(this IServiceCollection services)
    {
        services.AddScoped<IEmpresaRepositorio, EmpresaRepositorio>();
        services.AddScoped<IClienteRepositorio, ClienteRepositorio>();
        services.AddScoped<IUnidadeRepositorio, UnidadeRepositorio>();

        services.AddScoped<IEmpresaService, EmpresaService>();
        services.AddScoped<IClienteService, ClienteService>();
        services.AddScoped<IUnidadeService, UnidadeService>();
        services.AddScoped<ILogoService, LogoService>();
        services.AddScoped<IIdentidadePublicaService, IdentidadePublicaService>();

        services.AddSingleton<IValidator<CriarEmpresaRequest>, CriarEmpresaRequestValidator>();
        services.AddSingleton<IValidator<AtualizarEmpresaRequest>, AtualizarEmpresaRequestValidator>();
        services.AddSingleton<IValidator<CriarClienteRequest>, CriarClienteRequestValidator>();
        services.AddSingleton<IValidator<AtualizarClienteRequest>, AtualizarClienteRequestValidator>();
        services.AddSingleton<IValidator<SalvarUnidadeRequest>, SalvarUnidadeRequestValidator>();
        services.AddSingleton<IValidator<FiltroEmpresasRequest>, FiltroEmpresasRequestValidator>();
        services.AddSingleton<IValidator<FiltroClientesRequest>, FiltroClientesRequestValidator>();
        services.AddSingleton<IValidator<FiltroUnidadesRequest>, FiltroUnidadesRequestValidator>();

        return services;
    }
}
