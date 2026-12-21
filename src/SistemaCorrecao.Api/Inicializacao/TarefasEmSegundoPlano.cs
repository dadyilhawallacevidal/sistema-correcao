namespace SistemaCorrecao.Api.Inicializacao;

public static class TarefasEmSegundoPlano
{
    /// <summary>
    /// Ponto de extensão para o Hangfire (leitura OMR, PDFs, TRI) nas próximas fases.
    /// Nada é registrado nesta fase.
    /// </summary>
    public static IServiceCollection AdicionarTarefasEmSegundoPlano(this IServiceCollection services) => services;
}
