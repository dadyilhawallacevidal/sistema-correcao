namespace SistemaCorrecao.Testes.Integracao.Resultados;

public sealed class RotasResultados : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas => ["GET resultados/ping"];
}

public sealed class PingResultadosTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Ping_responde_204_so_a_quem_esta_autenticado()
    {
        await Api.Anonimo().Enviar("GET", "/resultados/ping").Json(401);
        await M.A1.Leitor.Http.Enviar("GET", "/resultados/ping").Json(204);
    }
}
