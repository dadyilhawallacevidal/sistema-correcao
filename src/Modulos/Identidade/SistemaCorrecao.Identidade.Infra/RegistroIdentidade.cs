using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Identidade.Application.Portas;
using SistemaCorrecao.Identidade.Application.Services;
using SistemaCorrecao.Identidade.Application.Validators;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Identidade.Infra.Repositorios;

namespace SistemaCorrecao.Identidade.Infra;

public static class RegistroIdentidade
{
    public static IServiceCollection AdicionarModuloIdentidade(this IServiceCollection services)
    {
        services.AddScoped<IUsuarioRepositorio, UsuarioRepositorio>();
        services.AddScoped<IVinculoRepositorio, VinculoRepositorio>();
        services.AddScoped<ISessaoRepositorio, SessaoRepositorio>();
        services.AddScoped<ITentativaLoginRepositorio, TentativaLoginRepositorio>();

        services.AddSingleton<IHashSenha, HashSenha>();
        services.AddSingleton<ITokenService, TokenService>();

        services.AddScoped<IAutenticacaoService, AutenticacaoService>();
        services.AddScoped<IUsuarioService, UsuarioService>();
        services.AddScoped<ICriadorDeAdministradorEmpresa, CriadorDeAdministradorEmpresa>();
        services.AddScoped<CarregadorDeContexto>();
        services.AddScoped<SemeadorAdminGeral>();

        services.AddSingleton<IValidator<LoginRequest>, LoginRequestValidator>();
        services.AddSingleton<IValidator<RefreshRequest>, RefreshRequestValidator>();
        services.AddSingleton<IValidator<TrocarClienteRequest>, TrocarClienteRequestValidator>();
        services.AddSingleton<IValidator<TrocarSenhaRequest>, TrocarSenhaRequestValidator>();
        services.AddSingleton<IValidator<CriarUsuarioRequest>, CriarUsuarioRequestValidator>();
        services.AddSingleton<IValidator<AtualizarUsuarioRequest>, AtualizarUsuarioRequestValidator>();
        services.AddSingleton<IValidator<FiltroUsuariosRequest>, FiltroUsuariosRequestValidator>();

        return services;
    }
}
