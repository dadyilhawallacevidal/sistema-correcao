using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;
using SistemaCorrecao.Api.Http;
using SistemaCorrecao.Api.Inicializacao;
using SistemaCorrecao.Api.Seguranca;
using SistemaCorrecao.Avaliacoes.Infra;
using SistemaCorrecao.Cadastros.Infra;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Identidade.Infra;
using SistemaCorrecao.Infra.Arquivos;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Infra.Jobs;
using SistemaCorrecao.Jobs.Infra;
using SistemaCorrecao.Leitura.Infra;
using SistemaCorrecao.Resultados.Infra;
using SistemaCorrecao.Templates.Infra;
using SistemaCorrecao.Tenancy.Infra;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((_, logger) => logger
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console(outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {CorrelationId}{NewLine}{Exception}"));

// Corpo pequeno por padrão (Kestrel e IIS); só o upload de logo amplia, com RequestSizeLimit.
const long CorpoMaximo = 256 * 1024;
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = CorpoMaximo);
builder.Services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = CorpoMaximo);

var services = builder.Services;

services.AddSingleton(TimeProvider.System);
services.AddScoped<ContextoAtual>();
services.AddScoped<IContextoAtual>(p => p.GetRequiredService<ContextoAtual>());
services.AddScoped<ITenantAtual>(p => p.GetRequiredService<ContextoAtual>());

static string Conexao(IServiceProvider p) => p.GetRequiredService<IConfiguration>().GetConnectionString("Principal")
    ?? throw new InvalidOperationException("Defina ConnectionStrings__Principal.");

services.AdicionarDados(Conexao);
services.AdicionarFilaDeJobs(builder.Configuration, Conexao);
services.AdicionarModuloIdentidade();
services.AdicionarModuloTenancy();
services.AdicionarSeguranca(builder.Configuration);
services.AdicionarLimiteDeLogin(builder.Configuration);

services.AddJobsModulo(builder.Configuration);
services.AddCadastrosModulo(builder.Configuration);
services.AddTemplatesModulo(builder.Configuration);
services.AddAvaliacoesModulo(builder.Configuration);
services.AddLeituraModulo(builder.Configuration);
services.AddResultadosModulo(builder.Configuration);

services.Configure<OpcoesArmazenamento>(builder.Configuration.GetSection(OpcoesArmazenamento.Secao));
services.AddSingleton<IPostConfigureOptions<OpcoesArmazenamento>>(p =>
    new PostConfigureOptions<OpcoesArmazenamento>(Options.DefaultName, opcoes =>
    {
        if (!string.IsNullOrWhiteSpace(opcoes.Caminho))
        {
            // Caminho relativo vale a partir da pasta da aplicação, não do diretório corrente.
            opcoes.Caminho = Path.GetFullPath(opcoes.Caminho, p.GetRequiredService<IHostEnvironment>().ContentRootPath);
        }
    }));
services.AddSingleton<IArmazenamentoArquivos, ArmazenamentoEmDisco>();
services.AddSingleton<IProcessadorLogo, ProcessadorLogo>();

services.AddControllers(o =>
    {
        o.Filters.Add<FiltroDeValidacao>();
        o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    })
    .ConfigureApiBehaviorOptions(o =>
    {
        o.InvalidModelStateResponseFactory = FiltroDeValidacao.RequisicaoInvalida;
        o.SuppressMapClientErrors = true;
    })
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.Converters.Add(new ConversorTrim());
        o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false));
    });

services.AddExceptionHandler<TratadorDeExcecoes>();
services.AddProblemDetails();

// Só Development tem origem padrão; nos demais ambientes, sem configuração a API não sobe.
string[] origens = [.. (builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [])
    .Where(o => !string.IsNullOrWhiteSpace(o))];
if (origens.Length == 0)
{
    origens = builder.Environment.IsDevelopment()
        ? ["http://localhost:4200"]
        : throw new InvalidOperationException("Defina Cors__Origens__0 com a origem do Angular.");
}

services.AddCors(o => o.AddDefaultPolicy(p => p
    .WithOrigins(origens)
    .AllowAnyHeader()
    .AllowAnyMethod()
    .WithExposedHeaders(CorrelacaoMiddleware.Cabecalho, "Retry-After", "Location", "ETag")));

services.AddEndpointsApiExplorer();
services.AddSwaggerGen(o =>
{
    o.SwaggerDoc("v1", new OpenApiInfo { Title = "Sistema de correção de provas", Version = "v1" });
    o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
    });
    o.AddSecurityRequirement(documento => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", documento)] = [],
    });
});

var app = builder.Build();

// Antes de tudo: o limite por IP precisa do IP do cliente, não o do proxy.
app.UseForwardedHeaders();
app.UseMiddleware<CorrelacaoMiddleware>();
// Por fora do tratador de exceções: assim o log vê o status final, não um 500 antes da tradução.
app.UseSerilogRequestLogging();
app.UseExceptionHandler();
app.UseStatusCodePages(async contexto =>
{
    var http = contexto.HttpContext;
    var erro = http.Response.StatusCode switch
    {
        StatusCodes.Status404NotFound => Erro.NaoEncontrado(),
        StatusCodes.Status415UnsupportedMediaType => Erro.ConteudoNaoSuportado(),
        StatusCodes.Status405MethodNotAllowed => Erro.MetodoNaoPermitido(),
        _ => null,
    };

    if (erro is not null)
    {
        await ProblemaHttp.EscreverAsync(http, erro);
    }
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UsarFontesDoCartao();
app.UsarArquivosDaSpa();
app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<ContextoMiddleware>();
app.UseAuthorization();
app.MapControllers();
app.MapearPainelDeJobs();
app.MapearSpa();

await PreparacaoDoBanco.PrepararAsync(app);
await app.RunAsync();

public partial class Program;
