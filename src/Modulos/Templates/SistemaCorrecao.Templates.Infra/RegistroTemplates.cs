using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmrEngine.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Application.Validators;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Infra.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;
using SistemaCorrecao.Templates.Infra.Motor;
using SistemaCorrecao.Templates.Infra.Persistencia;

namespace SistemaCorrecao.Templates.Infra;

public static class RegistroTemplates
{
    public static IServiceCollection AddTemplatesModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Só as peças do motor; o leitor por calibração é da Leitura (contrato, 6.3).
        services.AddOmrEngine();
        services.Replace(ServiceDescriptor.Singleton<ILayoutRepository, RepositorioDeLayouts>());

        services.AddScoped<ITemplateRepositorio, TemplateRepositorio>();
        services.AddScoped<IVersaoLayoutRepositorio, VersaoLayoutRepositorio>();
        services.AddScoped<ICalibracaoRepositorio, CalibracaoRepositorio>();
        services.AddScoped<IPosicaoRepositorio, PosicaoRepositorio>();
        services.AddScoped<IDesenhoLayoutRepositorio, DesenhoLayoutRepositorio>();
        services.AddScoped<IImagemDeTemplateRepositorio, ImagemDeTemplateRepositorio>();
        services.AddSingleton<IDesenhistaDeMaster, DesenhistaDeMaster>();
        services.AddSingleton<IMotorDeDesenho, MotorDoDesenho>();
        services.AddScoped<ILogosDoCliente, LogosDoCliente>();
        services.AddSingleton<IMotorDeLayout, MotorDeLayout>();
        services.AddSingleton<IOrigemDosMasters, OrigemDosMasters>();
        services.AddSingleton<ITratadorDeImagem, TratadorDeImagem>();

        // Importação do cartão: uma com recuperação por vez no processo (semáforo singleton).
        services.AddSingleton(new OpcoesDoOcr(
            configuracao["Ocr:Executavel"] is { Length: > 0 } executavel ? executavel : null));
        services.AddSingleton(PrazosDaImportacao.Padrao);
        services.AddSingleton<SemaforoDeImportacao>();
        services.AddSingleton<TravasPorTemplate>();
        services.AddSingleton<IReconhecedorDeTexto, ReconhecedorTesseract>();
        services.AddSingleton<IRecuperadorDeConteudo, RecuperadorDeConteudo>();

        services.AddScoped<AcessoTemplates>();
        services.AddScoped<ITemplateService, TemplateService>();
        services.AddScoped<ILayoutService, LayoutService>();
        services.AddScoped<ICalibracaoService, CalibracaoService>();
        services.AddScoped<IPosicaoService, PosicaoService>();
        services.AddScoped<IDesenhoService, DesenhoService>();
        services.AddScoped<ImportacaoDeDesenho>();
        services.AddScoped<IImagensDoDesenhoService, ImagensService>();
        services.AddScoped<ICargaInicialService, CargaInicialService>();
        services.AddScoped<IConsultaTemplates, ConsultaTemplates>();
        services.AdicionarJob<ExtrairLayoutParametros, ExtrairLayoutJob>(TipoJob.ExtrairLayout, Perfil.AdminCliente);
        services.AdicionarJob<RenderizarDesenhoParametros, RenderizarDesenhoJob>(
            TipoJob.RenderizarDesenho, Perfil.AdminCliente);

        services.AddSingleton<IValidator<FiltroTemplatesRequest>, FiltroTemplatesRequestValidator>();
        services.AddSingleton<IValidator<SalvarTemplateRequest>, SalvarTemplateRequestValidator>();
        services.AddSingleton<IValidator<ExtrairLayoutRequest>, ExtrairLayoutRequestValidator>();
        services.AddSingleton<IValidator<SalvarCalibracaoRequest>, SalvarCalibracaoRequestValidator>();
        services.AddSingleton<IValidator<SalvarPosicoesRequest>, SalvarPosicoesRequestValidator>();
        services.AddSingleton<IValidator<SalvarDesenhoRequest>, SalvarDesenhoRequestValidator>();
        services.AddSingleton<IValidator<RenderizarDesenhoRequest>, RenderizarDesenhoRequestValidator>();
        services.AddSingleton<IValidator<ImportarDesenhoRequest>, ImportarDesenhoRequestValidator>();
        services.AddSingleton<IValidator<ImportarDeArquivoRequest>, ImportarDeArquivoRequestValidator>();

        return services;
    }
}
