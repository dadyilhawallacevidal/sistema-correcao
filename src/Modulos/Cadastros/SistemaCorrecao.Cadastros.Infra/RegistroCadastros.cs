using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Cadastros.Contracts;

namespace SistemaCorrecao.Cadastros.Infra;

public static class RegistroCadastros
{
    public static IServiceCollection AddCadastrosModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Portas que os outros módulos consomem: troque o "Pendente" pela implementação.
        services.AddScoped<IConsultaCadastros, ConsultaCadastrosPendente>();
        return services;
    }
}
