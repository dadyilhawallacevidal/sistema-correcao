using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using OmrEngine.Contracts;
using OmrEngine.Imaging;
using OpenCvSharp;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Application.Services;
using SistemaCorrecao.Leitura.Application.Validators;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Leitura.Infra.Imagens;
using SistemaCorrecao.Leitura.Infra.Persistencia;

namespace SistemaCorrecao.Leitura.Infra;

public static class RegistroLeitura
{
    public static IServiceCollection AddLeituraModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        // Os jobs já rodam em paralelo: o OpenCV não precisa abrir as próprias linhas de execução.
        Cv2.SetNumThreads(1);
        services.Configure<LimitesDeEnvio>(configuracao.GetSection(LimitesDeEnvio.Secao));

        // Só as peças do motor; o leitor por calibração é deste sistema (contrato, 6.2) e o repositório
        // de layouts é o do módulo Templates (6.3).
        services.AddOmrEngine();
        services.TryAddSingleton<IQrDecoder, ZXingQrDecoder>();
        services.AddSingleton<ILeitorDeCartoes, LeitorDeCartoes>();
        services.AddSingleton<IImagensDeCartao, ImagensDeCartao>();

        services.AddScoped<ILoteRepositorio, LoteRepositorio>();
        services.AddScoped<ICartaoRepositorio, CartaoRepositorio>();
        services.AddScoped<IAlertaRepositorio, AlertaRepositorio>();
        services.AddScoped<IReferenciasDaLeitura, ReferenciasDaLeitura>();

        services.AddScoped<AcessoALeitura>();
        services.AddScoped<ILoteService, LoteService>();
        services.AddScoped<ICartaoService, CartaoService>();
        services.AddScoped<IRevisaoService, RevisaoService>();
        services.AddScoped<IAcaoDeCartaoService, AcaoDeCartaoService>();
        services.AddScoped<AlertaService>();
        services.AddScoped<IAlertaService>(p => p.GetRequiredService<AlertaService>());
        services.AddScoped<IProcessamentoDeCartao, ProcessamentoDeCartao>();
        services.AddScoped<IConsultaLeitura, ConsultaLeituraService>();

        services.AdicionarJob<ParametrosProcessarLote, ProcessarLoteJob>(TipoJob.ProcessarLote);
        services.AdicionarJob<ParametrosLerCartao, LerCartaoJob>(TipoJob.LerCartao);

        services.AddSingleton<IValidator<ReprocessarLoteRequest>, ReprocessarLoteRequestValidator>();
        services.AddSingleton<IValidator<DecisaoRequest>, DecisaoRequestValidator>();
        services.AddSingleton<IValidator<FlagsRequest>, FlagsRequestValidator>();
        services.AddSingleton<IValidator<VersaoRequest>, VersaoRequestValidator>();
        services.AddSingleton<IValidator<IdentificarRequest>, IdentificarRequestValidator>();
        services.AddSingleton<IValidator<DescartarRequest>, DescartarRequestValidator>();
        services.AddSingleton<IValidator<ReprocessarCartaoRequest>, ReprocessarCartaoRequestValidator>();
        services.AddSingleton<IValidator<FiltroDeLotesRequest>, FiltroDeLotesRequestValidator>();
        services.AddSingleton<IValidator<FiltroDeCartoesRequest>, FiltroDeCartoesRequestValidator>();
        services.AddSingleton<IValidator<FiltroDeAlertasRequest>, FiltroDeAlertasRequestValidator>();

        return services;
    }
}
