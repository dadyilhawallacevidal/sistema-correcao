using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Rota que alguém esqueceu de anotar: nem [Authorize], nem [AllowAnonymous].</summary>
[ApiController]
[Route("api/v1/teste-sem-atributo")]
public sealed class RotaSemAtributoController : ControllerBase
{
    [HttpGet]
    public IActionResult Obter() => Ok();
}

public sealed class RotaSemAtributoTestes(ApiFixture api) : TesteDeApi(api)
{
    private const string Rota = "/teste-sem-atributo";

    private WebApplicationFactory<Program> ComARota()
        => Api.CriarFabrica().WithWebHostBuilder(b => b.ConfigureTestServices(
            s => s.AddControllers().AddApplicationPart(typeof(RotaSemAtributoController).Assembly)));

    private static HttpClient ComToken(WebApplicationFactory<Program> fabrica, string? token)
    {
        var http = fabrica.CreateClient();
        if (token is not null)
        {
            http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        }

        return http;
    }

    [Fact]
    public async Task Sem_token_responde_401_e_com_token_valido_passa()
    {
        await using var fabrica = ComARota();

        var recusado = await ComToken(fabrica, null).Enviar("GET", Rota).Json(401);
        Assert.Equal("nao-autenticado", recusado.Texto("codigo"));

        await ComToken(fabrica, M.A1.Leitor.AccessToken).Enviar("GET", Rota).Json(200);
    }

    [Fact]
    public async Task Confere_a_sessao_e_a_troca_de_senha_como_nas_demais()
    {
        await using var fabrica = ComARota();
        var criado = await M.X.Admin.Http.Enviar("POST", "/usuarios", new
        {
            nome = "Recém-criado",
            email = $"sem-atributo-{M.Sufixo}@x.test",
            perfil = "Leitor",
            vinculos = new[] { new { clienteId = M.A1.Id } },
        }).Json(201);
        var login = await M.EntrarAsync(criado.Texto("email"), criado.Texto("senhaTemporaria"), M.A1.Dominio);

        var pendente = await ComToken(fabrica, login.Texto("accessToken")).Enviar("GET", Rota).Json(403);
        Assert.Equal("troca-senha-obrigatoria", pendente.Texto("codigo"));

        await M.A1.Leitor.Http.Enviar("POST", "/auth/logout").Json(204);
        await ComToken(fabrica, M.A1.Leitor.AccessToken).Enviar("GET", Rota).Json(401);
    }
}
