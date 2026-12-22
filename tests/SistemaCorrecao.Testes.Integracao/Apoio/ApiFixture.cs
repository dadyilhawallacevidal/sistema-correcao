using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace SistemaCorrecao.Testes.Integracao.Apoio;

/// <summary>Um PostgreSQL em container e a API inteira em memória, compartilhados pela suíte.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string EmailAdmin = "admin@plataforma.test";
    public const string SenhaAdmin = "Senha-Plataforma-2";
    public const string ChaveJwt = "chave-exclusiva-dos-testes-de-integracao-0123456789";
    private const string SenhaSemeada = "Senha-Plataforma-1";

    // Banco descartável: sem fsync, a suíte roda muito mais rápido. Várias fábricas da API usam o
    // mesmo banco, cada uma com seu pool, daí o limite de conexões maior.
    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder("postgres:16-alpine")
        .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off", "-c", "max_connections=300")
        .Build();
    private WebApplicationFactory<Program>? _fabrica;

    public string PastaDeArquivos { get; } = Path.Combine(Path.GetTempPath(), $"sc-integracao-{Guid.NewGuid():N}");

    public WebApplicationFactory<Program> Fabrica => _fabrica ?? throw new InvalidOperationException("Fixture não iniciada.");

    public async ValueTask InitializeAsync()
    {
        await _banco.StartAsync();
        // Só esta fábrica consome a fila; as avulsas ligam o servidor quando o teste pede.
        _fabrica = CriarFabrica(new() { ["Jobs:Servidor"] = "true" });

        var login = await Anonimo()
            .Enviar("POST", "/auth/login", new { email = EmailAdmin, senha = SenhaSemeada })
            .Json(200);
        await ComToken(login.Texto("accessToken"))
            .Enviar("POST", "/auth/trocar-senha", new { senhaAtual = SenhaSemeada, novaSenha = SenhaAdmin })
            .Json(200);
    }

    public async ValueTask DisposeAsync()
    {
        if (_fabrica is not null)
        {
            await _fabrica.DisposeAsync();
        }

        await _banco.DisposeAsync();
        if (Directory.Exists(PastaDeArquivos))
        {
            Directory.Delete(PastaDeArquivos, recursive: true);
        }
    }

    public WebApplicationFactory<Program> CriarFabrica(
        Dictionary<string, string?>? ajustes = null,
        string ambiente = "Testing")
    {
        var configuracao = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Principal"] = _banco.GetConnectionString(),
            ["Banco:MigrarNaInicializacao"] = "true",
            ["Jwt:Chave"] = ChaveJwt,
            ["Seguranca:IteracoesHash"] = "1000",
            ["Cors:Origens:0"] = "http://localhost:4200",
            // No TestServer a suíte inteira vem do mesmo "IP"; o limite real é testado à parte.
            ["Seguranca:TentativasPorIp"] = "100000",
            ["Armazenamento:Caminho"] = PastaDeArquivos,
            ["Jobs:Servidor"] = "false",
            ["Jobs:IntervaloDeConsultaMs"] = "100",
            ["Jobs:EsperaDeTentativaSegundos"] = "0",
            ["AdminGeral:Email"] = EmailAdmin,
            ["AdminGeral:Senha"] = SenhaSemeada,
        };
        foreach (var (chave, valor) in ajustes ?? [])
        {
            configuracao[chave] = valor;
        }

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(ambiente);
            // Valor nulo nos ajustes devolve a chave ao padrão da aplicação.
            foreach (var (chave, valor) in configuracao.Where(c => c.Value is not null))
            {
                builder.UseSetting(chave, valor);
            }
        });
    }

    public HttpClient Anonimo() => Fabrica.CreateClient();

    public HttpClient ComToken(string accessToken)
    {
        var http = Fabrica.CreateClient();
        http.DefaultRequestHeaders.Authorization = new("Bearer", accessToken);
        return http;
    }
}

[CollectionDefinition(Nome)]
public sealed class ColecaoApi : ICollectionFixture<ApiFixture>
{
    public const string Nome = "Api";
}
