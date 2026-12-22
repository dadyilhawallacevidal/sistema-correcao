using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Infra;

public static class RegistroResultados
{
    public static IServiceCollection AddResultadosModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Portas que os outros módulos consomem: troque o "Pendente" pela implementação.
        services.AddScoped<ICorrecao, CorrecaoPendente>();
        return services;
    }
}
