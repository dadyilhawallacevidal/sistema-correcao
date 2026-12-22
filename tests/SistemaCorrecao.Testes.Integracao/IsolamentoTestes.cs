using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Contrato, seção 4, regra 5: cliente e empresa não leem nem gravam o que é dos outros.</summary>
public sealed partial class IsolamentoTestes(ApiFixture api) : TesteDeApi(api)
{
    /// <summary>Uma requisição contra recurso alheio. A URL sai do próprio modelo da rota.</summary>
    private sealed record Ataque(
        string Metodo,
        string Rota,
        int Esperado,
        string? Id = null,
        string? ClienteId = null,
        object? Corpo = null,
        string Consulta = "")
    {
        public string Url => "/" + Rota.Replace("{id}", Id).Replace("{clienteId}", ClienteId) + Consulta;
    }

    /// <summary>Listagens e criação de unidade: não recebem id alheio; o teste é não vazar.</summary>
    private static readonly string[] Listagens =
    [
        "GET empresas", "GET clientes", "GET unidades", "GET unidades/distritos", "GET usuarios", "POST unidades",
    ];

    /// <summary>Anônimos por contrato ou restritos ao próprio usuário.</summary>
    private static readonly string[] SemRecursoAlheio =
    [
        "GET publico/identidade", "POST auth/login", "POST auth/refresh", "POST auth/logout", "GET auth/me",
        "POST auth/trocar-senha", "GET empresas/{id}/logo", "GET clientes/{id}/logo", "GET perfis",
        "GET health", "GET health/ready",
    ];

    private static object EmpresaValida(string nome) => new { nome = nome + " invadida", dominio = (string?)null };

    private static object ClienteValido(string nome) => new { nome = nome + " invadido" };

    private static object UnidadeValida => new { nome = "Escola invadida" };

    private static object UsuarioValido => new { nome = "Invadido", email = "invadido@fora.test", perfil = "Leitor" };

    private static MultipartFormDataContent Logo => HttpDeTeste.Arquivo(Imagens.Png(16, 16), "image/png");

    private static List<Ataque> DaEmpresaXContraY(Mundo m) =>
    [
        new("GET", "empresas/{id}", 404, m.Y.Id),
        new("PUT", "empresas/{id}", 404, m.Y.Id, Corpo: EmpresaValida(m.Y.Nome)),
        new("DELETE", "empresas/{id}", 403, m.Y.Id),
        new("POST", "empresas", 403, Corpo: new
        {
            nome = "Outra empresa", slug = "outra-" + m.Sufixo,
            administrador = new { nome = "Intruso", email = $"intruso-{m.Sufixo}@fora.test" },
        }),
        new("PUT", "empresas/{id}/logo", 404, m.Y.Id, Corpo: Logo),
        new("DELETE", "empresas/{id}/logo", 404, m.Y.Id),
        new("GET", "clientes/{id}", 404, m.B.Id),
        new("PUT", "clientes/{id}", 404, m.B.Id, Corpo: ClienteValido(m.B.Nome)),
        new("DELETE", "clientes/{id}", 404, m.B.Id),
        new("PUT", "clientes/{id}/logo", 404, m.B.Id, Corpo: Logo),
        new("DELETE", "clientes/{id}/logo", 404, m.B.Id),
        new("POST", "clientes", 403, Corpo: new { empresaId = m.Y.Id, nome = "Plantado", slug = "plantado-" + m.Sufixo }),
        new("POST", "auth/trocar-cliente", 403, Corpo: new { clienteId = m.B.Id }),
        new("GET", "unidades/{id}", 404, m.B.Unidade1),
        new("PUT", "unidades/{id}", 404, m.B.Unidade1, Corpo: UnidadeValida),
        new("DELETE", "unidades/{id}", 404, m.B.Unidade1),
        new("GET", "usuarios/{id}", 404, m.B.Admin.Id),
        new("PUT", "usuarios/{id}", 404, m.B.Admin.Id, Corpo: UsuarioValido),
        new("DELETE", "usuarios/{id}", 404, m.B.Admin.Id),
        new("POST", "usuarios/{id}/redefinir-senha", 404, m.B.Admin.Id),
        new("GET", "usuarios/{id}/vinculos", 404, m.B.Admin.Id),
        new("PUT", "usuarios/{id}/vinculos/{clienteId}", 404, m.B.Admin.Id, m.A1.Id),
        new("DELETE", "usuarios/{id}/vinculos/{clienteId}", 404, m.B.Admin.Id, m.B.Id),
        new("PUT", "usuarios/{id}/vinculos/{clienteId}", 404, m.A1.Leitor.Id, m.B.Id),
        new("DELETE", "usuarios/{id}/vinculos/{clienteId}", 404, m.A1.Leitor.Id, m.B.Id),
        new("PUT", "usuarios/{id}/vinculos/{clienteId}", 404, m.A1.Leitor.Id, m.A1.Id, new { unidadeId = m.B.Unidade1 }),
        new("POST", "usuarios", 403, Corpo: new
        {
            empresaId = m.Y.Id, nome = "Plantado", email = $"plantado-{m.Sufixo}@fora.test", perfil = "AdminEmpresa",
        }),
        new("POST", "usuarios", 404, Corpo: new
        {
            nome = "Plantado", email = $"plantado2-{m.Sufixo}@fora.test", perfil = "Leitor",
            vinculos = new[] { new { clienteId = m.B.Id } },
        }),
        new("GET", "usuarios", 404, Consulta: $"?clienteId={m.B.Id}"),
    ];

    private static List<Ataque> DoGestorDeA1Contra(Mundo m, ClienteDeTeste alvo, EmpresaDeTeste empresaAlvo)
    {
        var mesmaEmpresa = empresaAlvo.Id == m.X.Id;
        return
        [
            new("GET", "empresas/{id}", 403, empresaAlvo.Id),
            new("PUT", "empresas/{id}", 403, empresaAlvo.Id, Corpo: EmpresaValida(empresaAlvo.Nome)),
            new("DELETE", "empresas/{id}", 403, empresaAlvo.Id),
            new("PUT", "empresas/{id}/logo", 403, empresaAlvo.Id, Corpo: Logo),
            new("DELETE", "empresas/{id}/logo", 403, empresaAlvo.Id),
            new("GET", "clientes/{id}", 404, alvo.Id),
            new("PUT", "clientes/{id}", 403, alvo.Id, Corpo: ClienteValido(alvo.Nome)),
            new("DELETE", "clientes/{id}", 403, alvo.Id),
            new("PUT", "clientes/{id}/logo", 403, alvo.Id, Corpo: Logo),
            new("DELETE", "clientes/{id}/logo", 403, alvo.Id),
            new("POST", "clientes", 403, Corpo: new { empresaId = empresaAlvo.Id, nome = "Plantado", slug = "p-" + m.Sufixo }),
            new("POST", "auth/trocar-cliente", 403, Corpo: new { clienteId = alvo.Id }),
            new("GET", "unidades/{id}", 404, alvo.Unidade1),
            new("PUT", "unidades/{id}", 404, alvo.Unidade1, Corpo: UnidadeValida),
            new("DELETE", "unidades/{id}", 404, alvo.Unidade1),
            new("GET", "usuarios/{id}", 404, alvo.Admin.Id),
            new("PUT", "usuarios/{id}", 404, alvo.Admin.Id, Corpo: UsuarioValido),
            new("DELETE", "usuarios/{id}", 404, alvo.Admin.Id),
            new("POST", "usuarios/{id}/redefinir-senha", 404, alvo.Admin.Id),
            new("GET", "usuarios/{id}/vinculos", 404, alvo.Admin.Id),
            new("PUT", "usuarios/{id}/vinculos/{clienteId}", 404, alvo.Admin.Id, m.A1.Id),
            // Remoção idempotente: na mesma empresa não há o que remover (204); em outra, não existe.
            new("DELETE", "usuarios/{id}/vinculos/{clienteId}", mesmaEmpresa ? 204 : 404, alvo.Admin.Id, m.A1.Id),
            new("PUT", "usuarios/{id}/vinculos/{clienteId}", 404, m.A1.Leitor.Id, alvo.Id),
            new("DELETE", "usuarios/{id}/vinculos/{clienteId}", 404, m.A1.Leitor.Id, alvo.Id),
            new("PUT", "usuarios/{id}/vinculos/{clienteId}", 404, m.A1.Leitor.Id, m.A1.Id, new { unidadeId = alvo.Unidade1 }),
            new("POST", "usuarios", 404, Corpo: new
            {
                nome = "Plantado", email = $"plantado-{m.Sufixo}-{alvo.Id[^6..]}@fora.test", perfil = "Leitor",
                vinculos = new[] { new { clienteId = alvo.Id } },
            }),
            new("GET", "usuarios", 404, Consulta: $"?clienteId={alvo.Id}"),
        ];
    }

    private static async Task ExecutarAsync(HttpClient atacante, IEnumerable<Ataque> ataques)
    {
        List<string> falhas = [];
        foreach (var ataque in ataques)
        {
            using var resposta = await atacante.Enviar(ataque.Metodo, ataque.Url, ataque.Corpo);
            if ((int)resposta.StatusCode != ataque.Esperado)
            {
                falhas.Add($"{ataque.Metodo} {ataque.Url}: esperado {ataque.Esperado}, veio {(int)resposta.StatusCode}");
            }
        }

        Assert.True(falhas.Count == 0, string.Join(Environment.NewLine, falhas));
    }

    private static async Task NaoVazaAsync(HttpClient observador, IEnumerable<string> segredos, params string[] rotas)
    {
        foreach (var rota in rotas)
        {
            using var resposta = await observador.Enviar("GET", rota);
            var corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            Assert.True((int)resposta.StatusCode is 200 or 403 or 404, $"GET {rota}: {(int)resposta.StatusCode} {corpo}");
            foreach (var segredo in segredos)
            {
                Assert.False(corpo.Contains(segredo, StringComparison.OrdinalIgnoreCase), $"GET {rota} vazou {segredo}: {corpo}");
            }
        }
    }

    private string[] Consultas() =>
    [
        "/empresas?tamanho=100", $"/empresas?busca={M.Sufixo}", "/clientes?tamanho=100", $"/clientes?busca={M.Sufixo}",
        "/unidades?tamanho=100", "/unidades/distritos", "/usuarios?tamanho=100", $"/usuarios?busca={M.Sufixo}&tamanho=100",
        "/auth/me", "/perfis",
    ];

    [Fact]
    public async Task Empresa_X_nao_le_nem_grava_recurso_da_empresa_Y()
    {
        var antes = await M.FotografarAsync(M.Y, M.B);

        // Sem cliente ativo e com um cliente próprio ativo: nenhum dos dois alcança Y.
        var semCliente = M.X.Admin.Http;
        var comCliente = await M.AdminEmpresaEmAsync(M.X, M.A1.Id);
        await ExecutarAsync(comCliente, DaEmpresaXContraY(M));
        await ExecutarAsync(semCliente, DaEmpresaXContraY(M).Where(a => !a.Rota.StartsWith("unidades", StringComparison.Ordinal)));

        string[] segredos = [M.Y.Id, M.Y.Nome, M.Y.Admin.Email, .. M.B.Segredos];
        await NaoVazaAsync(comCliente, segredos, [.. Consultas(), $"/clientes?empresaId={M.Y.Id}", $"/usuarios?empresaId={M.Y.Id}&tamanho=100"]);
        await NaoVazaAsync(semCliente, segredos, "/empresas", "/clientes", "/usuarios?tamanho=100", "/auth/me");

        Assert.Equal(antes, await M.FotografarAsync(M.Y, M.B));
    }

    [Fact]
    public async Task Gestor_de_A1_nao_le_nem_grava_recurso_de_outro_cliente_da_mesma_empresa()
    {
        var antes = await M.FotografarAsync(M.X, M.A2);

        await ExecutarAsync(M.A1.Admin.Http, DoGestorDeA1Contra(M, M.A2, M.X));
        await NaoVazaAsync(M.A1.Admin.Http, M.A2.Segredos, [.. Consultas(), $"/unidades?distrito={Uri.EscapeDataString(M.A2.Distrito)}"]);

        Assert.Equal(antes, await M.FotografarAsync(M.X, M.A2));
    }

    [Fact]
    public async Task Gestor_de_A1_nao_le_nem_grava_recurso_de_cliente_de_outra_empresa()
    {
        var antes = await M.FotografarAsync(M.Y, M.B);

        await ExecutarAsync(M.A1.Admin.Http, DoGestorDeA1Contra(M, M.B, M.Y));
        await NaoVazaAsync(M.A1.Admin.Http, [M.Y.Id, M.Y.Nome, M.Y.Admin.Email, .. M.B.Segredos], Consultas());

        Assert.Equal(antes, await M.FotografarAsync(M.Y, M.B));
    }

    [Theory]
    [InlineData("leitor")]
    [InlineData("operador-restrito")]
    public async Task Leitor_e_operador_nao_alcancam_outro_cliente_nem_escrevem(string quem)
    {
        var conta = quem == "leitor" ? M.A1.Leitor : M.Restrito;
        var antes = await M.FotografarAsync(M.Y, M.B);

        await ExecutarAsync(conta.Http,
        [
            new("GET", "unidades/{id}", 404, M.B.Unidade1),
            new("PUT", "unidades/{id}", 403, M.B.Unidade1, Corpo: UnidadeValida),
            new("DELETE", "unidades/{id}", 403, M.B.Unidade1),
            new("POST", "unidades", 403, Corpo: UnidadeValida),
            new("GET", "clientes/{id}", 403, M.B.Id),
            new("GET", "clientes", 403),
            new("GET", "empresas/{id}", 403, M.Y.Id),
            new("GET", "usuarios", 403),
            new("GET", "usuarios/{id}", 403, M.B.Admin.Id),
            new("GET", "perfis", 403),
            new("POST", "auth/trocar-cliente", 403, Corpo: new { clienteId = M.B.Id }),
        ]);
        await NaoVazaAsync(conta.Http, [M.Y.Id, M.Y.Nome, .. M.B.Segredos], "/unidades", "/unidades/distritos", "/auth/me");

        Assert.Equal(antes, await M.FotografarAsync(M.Y, M.B));
    }

    [Fact]
    public async Task Vinculo_restrito_a_uma_unidade_so_enxerga_a_propria()
    {
        var lista = await M.Restrito.Http.Enviar("GET", "/unidades").Json(200);
        Assert.Equal([M.A1.Unidade1], lista.Ids());

        await M.Restrito.Http.Enviar("GET", $"/unidades/{M.A1.Unidade1}").Json(200);
        await M.Restrito.Http.Enviar("GET", $"/unidades/{M.A1.Unidade2}").Json(404);

        var eu = await M.Restrito.Http.Enviar("GET", "/auth/me").Json(200);
        Assert.Equal(M.A1.Unidade1, eu.Texto("unidadeAtiva.id"));
        Assert.Equal(M.A1.Unidade1, HttpDeTeste.ClaimsDe(M.Restrito.AccessToken).Texto("unidade_id"));
    }

    [Fact]
    public async Task AdminGeral_so_ve_dado_de_cliente_do_cliente_ativo()
    {
        var noA1 = await M.GeralEmAsync(M.A1.Id);

        await noA1.Enviar("GET", $"/unidades/{M.B.Unidade1}").Json(404);
        await NaoVazaAsync(noA1, [M.B.Unidade1, M.B.Distrito, M.A2.Unidade1], "/unidades?tamanho=100", "/unidades/distritos");
    }

    [Fact]
    public async Task Cliente_informado_no_corpo_ou_na_consulta_nao_muda_o_tenant()
    {
        var criada = await M.A1.Admin.Http
            .Enviar("POST", $"/unidades?clienteId={M.B.Id}", new { nome = "Escola do corpo", clienteId = M.B.Id, tenantId = 1 })
            .Json(201);
        var id = criada.Texto("id");

        await M.A1.Admin.Http.Enviar("GET", $"/unidades/{id}").Json(200);
        var emB = await M.B.Admin.Http.Enviar("GET", $"/unidades?tamanho=100&clienteId={M.A1.Id}").Json(200);
        Assert.DoesNotContain(id, emB.Ids());
        Assert.Equal(2, emB.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Gestor_de_um_cliente_nao_controla_conta_que_atende_outros()
    {
        var antes = await M.FotografarAsync(M.X, M.A2);

        await M.A1.Admin.Http.Enviar("PUT", $"/usuarios/{M.Multi.Id}", UsuarioValido).Json(403);
        await M.A1.Admin.Http.Enviar("DELETE", $"/usuarios/{M.Multi.Id}").Json(403);
        await M.A1.Admin.Http.Enviar("POST", $"/usuarios/{M.Multi.Id}/redefinir-senha").Json(403);

        var detalhe = await M.A1.Admin.Http.Enviar("GET", $"/usuarios/{M.Multi.Id}").Json(200);
        Assert.Equal([M.A1.Id], detalhe.GetProperty("vinculos").EnumerateArray().Select(v => v.Texto("clienteId")));
        await NaoVazaAsync(M.A1.Admin.Http, [M.A2.Id, M.A2.Nome], $"/usuarios/{M.Multi.Id}", $"/usuarios/{M.Multi.Id}/vinculos");

        Assert.Equal(antes, await M.FotografarAsync(M.X, M.A2));
    }

    [Fact]
    public async Task Logout_nao_encerra_sessao_de_outro_usuario()
    {
        await M.A1.Admin.Http.Enviar("POST", "/auth/logout", new { refreshToken = M.B.Admin.RefreshToken }).Json(204);

        await Api.Anonimo().Enviar("POST", "/auth/refresh", new { refreshToken = M.B.Admin.RefreshToken }).Json(200);
    }

    [Fact]
    public async Task Toda_rota_protegida_responde_401_sem_token()
    {
        var anonimo = Api.Anonimo();
        string[] anonimas =
        [
            "GET publico/identidade", "POST auth/login", "POST auth/refresh", "GET empresas/{id}/logo",
            "GET clientes/{id}/logo", "GET health", "GET health/ready",
        ];

        foreach (var rota in RotasDaApi().Except(anonimas).Except(CoberturaDeRotas.DosModulos().SelectMany(c => c.Anonimas)))
        {
            var partes = rota.Split(' ');
            var url = "/" + ParametroDeRota().Replace(
                partes[1], p => p.Value.Contains(":int", StringComparison.Ordinal) ? "1" : Guid.NewGuid().ToString());
            using var resposta = await anonimo.Enviar(partes[0], url, partes[1].EndsWith("/logo", StringComparison.Ordinal) && partes[0] == "PUT" ? Logo : null);
            Assert.True((int)resposta.StatusCode == 401, $"{rota}: {(int)resposta.StatusCode}");
        }
    }

    [Fact]
    public void Toda_rota_da_API_esta_na_bateria_de_isolamento()
    {
        var atacadas = DaEmpresaXContraY(M).Concat(DoGestorDeA1Contra(M, M.B, M.Y)).Select(a => $"{a.Metodo} {a.Rota}");
        var cobertas = atacadas
            .Concat(Listagens)
            .Concat(SemRecursoAlheio)
            .Concat(CoberturaDeRotas.DosModulos().SelectMany(c => c.Rotas));

        Assert.Equal(
            RotasDaApi().Order(StringComparer.Ordinal),
            cobertas.Distinct().Order(StringComparer.Ordinal));
    }

    [GeneratedRegex(@"\{[^}]+\}")]
    private static partial Regex ParametroDeRota();

    private List<string> RotasDaApi() =>
    [
        .. Api.Fabrica.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.TrimStart('/').StartsWith("api/", StringComparison.Ordinal))
            .SelectMany(e => e.Metadata.GetRequiredMetadata<HttpMethodMetadata>().HttpMethods
                .Select(m => $"{m} {e.RoutePattern.RawText!.Replace("api/v1/", string.Empty, StringComparison.Ordinal)}")),
    ];
}
