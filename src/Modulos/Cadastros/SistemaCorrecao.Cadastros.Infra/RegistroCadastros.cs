using FluentValidation;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Cadastros.Application.Jobs;
using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Application.Services;
using SistemaCorrecao.Cadastros.Application.Validators;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Cadastros.Infra.Dados;
using SistemaCorrecao.Cadastros.Infra.Planilhas;
using SistemaCorrecao.Compartilhado.Jobs;

namespace SistemaCorrecao.Cadastros.Infra;

public static class RegistroCadastros
{
    public static IServiceCollection AddCadastrosModulo(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddScoped<ITurmaRepositorio, TurmaRepositorio>();
        services.AddScoped<IAlunoRepositorio, AlunoRepositorio>();
        services.AddScoped<IImportacaoRepositorio, ImportacaoRepositorio>();

        services.AddScoped<ITurmaService, TurmaService>();
        services.AddScoped<IAlunoService, AlunoService>();
        services.AddScoped<IImportacaoService, ImportacaoService>();
        services.AddScoped<ArquivoDaImportacao>();
        services.AddScoped<VerificacaoDeImportacao>();
        services.AddSingleton<ILeitorDePlanilha>(new LeitorDePlanilhaXlsx(new LimitesDePlanilha()));

        services.AddSingleton<IValidator<SalvarTurmaRequest>, SalvarTurmaRequestValidator>();
        services.AddSingleton<IValidator<SalvarAlunoRequest>, SalvarAlunoRequestValidator>();
        services.AddSingleton<IValidator<FiltroTurmasRequest>, FiltroTurmasRequestValidator>();
        services.AddSingleton<IValidator<FiltroAlunosRequest>, FiltroAlunosRequestValidator>();
        services.AddSingleton<IValidator<FiltroLinhasRequest>, FiltroLinhasRequestValidator>();
        // Sem IValidator<>: quem chama é o serviço, para manter as chaves "mapeamento.<Campo>".
        services.AddSingleton<MapeamentoImportacaoValidator>();

        services.AdicionarJob<ValidarImportacaoParametros, ValidarImportacaoJob>(TipoJob.ValidarImportacao);
        services.AdicionarJob<ImportarAlunosParametros, ImportarAlunosJob>(TipoJob.ImportarAlunos);
        services.AdicionarTarefaDiaria<ImportacaoService>();

        // O que os outros módulos consomem.
        services.AddScoped<IConsultaCadastros, ConsultaCadastros>();
        return services;
    }
}
