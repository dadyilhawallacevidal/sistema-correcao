namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

public sealed class RotasAvaliacoes : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas => ["GET avaliacoes/ping"];
}

public sealed class PingAvaliacoesTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Ping_responde_204_so_a_quem_esta_autenticado()
    {
        await Api.Anonimo().Enviar("GET", "/avaliacoes/ping").Json(401);
        await M.A1.Leitor.Http.Enviar("GET", "/avaliacoes/ping").Json(204);
    }
}
