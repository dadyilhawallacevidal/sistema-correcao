namespace SistemaCorrecao.Testes.Integracao.Apoio;

/// <summary>Cada teste recebe o próprio mundo, para não depender da ordem de execução.</summary>
[Collection(ColecaoApi.Nome)]
public abstract class TesteDeApi(ApiFixture api) : IAsyncLifetime
{
    protected ApiFixture Api { get; } = api;

    protected Mundo M { get; private set; } = null!;

    public async ValueTask InitializeAsync() => M = await Mundo.CriarAsync(Api);

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
