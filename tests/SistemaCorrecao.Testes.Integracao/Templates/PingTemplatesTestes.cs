namespace SistemaCorrecao.Testes.Integracao.Templates;

public sealed class RotasTemplates : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas => ["GET templates/ping"];
}

public sealed class PingTemplatesTestes(ApiFixture api) : TesteDeApi(api)
{
    [Fact]
    public async Task Ping_responde_204_so_a_quem_esta_autenticado()
    {
        await Api.Anonimo().Enviar("GET", "/templates/ping").Json(401);
        await M.A1.Leitor.Http.Enviar("GET", "/templates/ping").Json(204);
    }
}
