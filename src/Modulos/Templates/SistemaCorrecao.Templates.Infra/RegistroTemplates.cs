using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra;

public static class RegistroTemplates
{
    public static IServiceCollection AddTemplatesModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Portas que os outros módulos consomem: troque o "Pendente" pela implementação.
        services.AddScoped<IConsultaTemplates, ConsultaTemplatesPendente>();
        // Só as peças do motor; o leitor por calibração e o repositório de layouts são deste sistema (contrato, 6.2 e 6.3).
        services.AddOmrEngine();
        return services;
    }
}
