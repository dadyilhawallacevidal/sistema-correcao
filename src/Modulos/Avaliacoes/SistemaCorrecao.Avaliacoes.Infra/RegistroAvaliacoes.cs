using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Application.Jobs;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Avaliacoes.Application.Services;
using SistemaCorrecao.Avaliacoes.Application.Validators;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Avaliacoes.Infra.Documentos;
using SistemaCorrecao.Avaliacoes.Infra.Persistencia;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;

namespace SistemaCorrecao.Avaliacoes.Infra;

public static class RegistroAvaliacoes
{
    public static IServiceCollection AddAvaliacoesModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddScoped<ISimuladoRepositorio, SimuladoRepositorio>();
        services.AddScoped<IProvaRepositorio, ProvaRepositorio>();
        services.AddScoped<IParticipanteRepositorio, ParticipanteRepositorio>();
        services.AddScoped<IDocumentoRepositorio, DocumentoRepositorio>();
        services.AddScoped<INomesDeUsuarios, NomesDeUsuarios>();
        services.AddScoped<IClienteAtual, ClienteAtual>();
        services.AddSingleton<IGeradorDeDocumentos, GeradorDeDocumentosPdf>();

        services.AddScoped<AcessoAoSimulado>();
        services.AddScoped<ISimuladoService, SimuladoService>();
        services.AddScoped<IProvaService, ProvaService>();
        services.AddScoped<IDocumentoService, DocumentoService>();

        // Portas que os outros módulos consomem.
        services.AddScoped<IConsultaAvaliacoes, ConsultaAvaliacoes>();
        services.AddScoped<IParticipacaoAvaliacoes, ParticipacaoAvaliacoes>();
        services.AddScoped<IRecalculoPendente, RecalculoPendenteDaProva>();

        services.AddSingleton<IValidator<FiltroSimuladosRequest>, FiltroSimuladosRequestValidator>();
        services.AddSingleton<IValidator<FiltroHistoricoRequest>, FiltroHistoricoRequestValidator>();
        services.AddSingleton<IValidator<SalvarSimuladoRequest>, SalvarSimuladoRequestValidator>();
        services.AddSingleton<IValidator<TransicaoRequest>, TransicaoRequestValidator>();
        services.AddSingleton<IValidator<SalvarProvaRequest>, SalvarProvaRequestValidator>();
        services.AddSingleton<IValidator<AtualizarQuestaoRequest>, AtualizarQuestaoRequestValidator>();
        services.AddSingleton<IValidator<GerarDocumentosRequest>, GerarDocumentosRequestValidator>();

        services.AdicionarJob<GerarDocumentosParametros, GerarDocumentosJob>(TipoJob.GerarCartoes, Perfil.Operador);
        services.AdicionarJob<GerarDocumentosParametros, GerarDocumentosJob>(TipoJob.GerarListaPresenca, Perfil.Operador);
        return services;
    }
}
