using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Leitura.Infra;

public static class RegistroLeitura
{
    public static IServiceCollection AddLeituraModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Portas que os outros módulos consomem: troque o "Pendente" pela implementação.
        services.AddScoped<IConsultaLeitura, ConsultaLeituraPendente>();
        // Só as peças do motor; o leitor por calibração e o repositório de layouts são deste sistema (contrato, 6.2 e 6.3).
        services.AddOmrEngine();
        return services;
    }
}
