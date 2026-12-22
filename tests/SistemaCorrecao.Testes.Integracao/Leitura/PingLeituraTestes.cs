namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class RotasLeitura : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas => ["GET leitura/ping"];
}

public sealed class PingLeituraTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Ping_responde_204_so_a_quem_esta_autenticado()
    {
        await Api.Anonimo().Enviar("GET", "/leitura/ping").Json(401);
        await M.A1.Leitor.Http.Enviar("GET", "/leitura/ping").Json(204);
    }
}
