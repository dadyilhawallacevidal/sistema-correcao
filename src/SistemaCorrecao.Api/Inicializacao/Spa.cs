namespace SistemaCorrecao.Api.Inicializacao;

/// <summary>O Angular compilado em <c>wwwroot</c>, na mesma origem da API.</summary>
public static class Spa
{
    private const string Index = "index.html";

    // Rotas do Angular: tudo o que não é arquivo nem começa por api/ ou hangfire/.
    private const string Rotas = "{*caminho:nonfile:regex(^(?!(api|hangfire)(/|$)).*$)}";

    private static StaticFileOptions Arquivos => new()
    {
        OnPrepareResponse = contexto =>
        {
            // Os demais arquivos têm hash no nome; o index precisa ser conferido a cada carga.
            if (contexto.File.Name == Index)
            {
                contexto.Context.Response.Headers.CacheControl = "no-cache";
            }
        },
    };

    /// <summary>Antes do roteamento: os arquivos são públicos e não passam pela autenticação.</summary>
    public static void UsarArquivosDaSpa(this IApplicationBuilder app)
    {
        app.UseDefaultFiles();
        app.UseStaticFiles(Arquivos);
    }

    /// <summary>Um endereço do Angular aberto direto devolve o <c>index.html</c>; <c>/api</c> continua 404.</summary>
    public static void MapearSpa(this IEndpointRouteBuilder rotas)
        => rotas.MapFallbackToFile(Rotas, Index, Arquivos).AllowAnonymous();
}
