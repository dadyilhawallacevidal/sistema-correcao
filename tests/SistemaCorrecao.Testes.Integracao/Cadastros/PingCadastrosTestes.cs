namespace SistemaCorrecao.Testes.Integracao.Cadastros;

public sealed class RotasCadastros : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas => ["GET cadastros/ping"];
}

public sealed class PingCadastrosTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Ping_responde_204_so_a_quem_esta_autenticado()
    {
        await Api.Anonimo().Enviar("GET", "/cadastros/ping").Json(401);
        await M.A1.Leitor.Http.Enviar("GET", "/cadastros/ping").Json(204);
    }
}
