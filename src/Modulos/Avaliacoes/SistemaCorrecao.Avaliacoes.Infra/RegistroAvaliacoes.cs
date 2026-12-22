using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Contracts;

namespace SistemaCorrecao.Avaliacoes.Infra;

public static class RegistroAvaliacoes
{
    public static IServiceCollection AddAvaliacoesModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Portas que os outros módulos consomem: troque o "Pendente" pela implementação.
        services.AddScoped<IConsultaAvaliacoes, ConsultaAvaliacoesPendente>();
        services.AddScoped<IParticipacaoAvaliacoes, ParticipacaoAvaliacoesPendente>();
        return services;
    }
}
