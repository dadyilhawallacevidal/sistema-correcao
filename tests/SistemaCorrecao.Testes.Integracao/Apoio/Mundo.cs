using System.Text;

namespace SistemaCorrecao.Testes.Integracao.Apoio;

public sealed record Conta(string Id, string Email, string Senha, string Dominio, HttpClient Http, JsonElement Sessao)
{
    public string AccessToken => Sessao.Texto("accessToken");

    public string RefreshToken => Sessao.Texto("refreshToken");
}

public sealed record EmpresaDeTeste(string Id, string Nome, string Slug, string Dominio, Conta Admin);

public sealed record ClienteDeTeste(
    string Id,
    string Nome,
    string Slug,
    string Dominio,
    string Distrito,
    string Unidade1,
    string Unidade2,
    Conta Admin,
    Conta Leitor)
{
    /// <summary>Tudo o que nunca pode aparecer para quem é de fora.</summary>
    public string[] Segredos => [Id, Nome, Distrito, Unidade1, Unidade2, Admin.Id, Admin.Email, Leitor.Id, Leitor.Email];
}

/// <summary>
/// Cenário criado pela própria API, com sufixo único por teste: empresa X (clientes A1 e A2) e
/// empresa Y (cliente B), cada cliente com duas unidades, um AdminCliente e um Leitor.
/// </summary>
public sealed class Mundo
{
    private const string SenhaDasContas = "Conta-Segura-2026";

    private Mundo(ApiFixture api) => Api = api;

    public ApiFixture Api { get; }

    public string Sufixo { get; } = Guid.NewGuid().ToString("N")[..10];

    /// <summary>AdminGeral sem cliente ativo.</summary>
    public HttpClient Geral { get; private set; } = null!;

    public EmpresaDeTeste X { get; private set; } = null!;

    public EmpresaDeTeste Y { get; private set; } = null!;

    public ClienteDeTeste A1 { get; private set; } = null!;

    public ClienteDeTeste A2 { get; private set; } = null!;

    public ClienteDeTeste B { get; private set; } = null!;

    /// <summary>Operador com vínculo em A1 e A2 (entra em A1 pelo domínio).</summary>
    public Conta Multi { get; private set; } = null!;

    /// <summary>Operador de A1 restrito à primeira unidade.</summary>
    public Conta Restrito { get; private set; } = null!;

    public static async Task<Mundo> CriarAsync(ApiFixture api)
    {
        var mundo = new Mundo(api);
        var admin = await mundo.EntrarAsync(ApiFixture.EmailAdmin, ApiFixture.SenhaAdmin, null);
        mundo.Geral = api.ComToken(admin.Texto("accessToken"));

        mundo.X = await mundo.CriarEmpresaAsync("x");
        mundo.Y = await mundo.CriarEmpresaAsync("y");
        mundo.A1 = await mundo.CriarClienteAsync(mundo.X, "a1");
        mundo.A2 = await mundo.CriarClienteAsync(mundo.X, "a2");
        mundo.B = await mundo.CriarClienteAsync(mundo.Y, "b");

        mundo.Multi = await mundo.CriarContaAsync(mundo.X.Admin.Http, mundo.A1.Dominio, new
        {
            nome = "Operador dos dois",
            email = $"multi-{mundo.Sufixo}@x.test",
            perfil = "Operador",
            vinculos = new[] { new { clienteId = mundo.A1.Id }, new { clienteId = mundo.A2.Id } },
        });
        mundo.Restrito = await mundo.CriarContaAsync(mundo.X.Admin.Http, mundo.A1.Dominio, new
        {
            nome = "Operador restrito",
            email = $"restrito-{mundo.Sufixo}@x.test",
            perfil = "Operador",
            vinculos = new[] { new { clienteId = mundo.A1.Id, unidadeId = mundo.A1.Unidade1 } },
        });

        return mundo;
    }

    public Task<JsonElement> EntrarAsync(string email, string senha, string? dominio, bool manterConectado = false)
        => Api.Anonimo()
            .Enviar("POST", "/auth/login", new { email, senha, dominio, manterConectado })
            .Json(200);

    /// <summary>Sessão nova da mesma conta, já no cliente pedido.</summary>
    public async Task<HttpClient> EmClienteAsync(string email, string senha, string? dominio, string clienteId)
    {
        var login = await EntrarAsync(email, senha, dominio);
        var troca = await Api.ComToken(login.Texto("accessToken"))
            .Enviar("POST", "/auth/trocar-cliente", new { clienteId })
            .Json(200);
        return Api.ComToken(troca.Texto("accessToken"));
    }

    public Task<HttpClient> GeralEmAsync(string clienteId)
        => EmClienteAsync(ApiFixture.EmailAdmin, ApiFixture.SenhaAdmin, null, clienteId);

    public Task<HttpClient> AdminEmpresaEmAsync(EmpresaDeTeste empresa, string clienteId)
        => EmClienteAsync(empresa.Admin.Email, empresa.Admin.Senha, empresa.Dominio, clienteId);

    /// <summary>Cria o usuário, faz o primeiro login e troca a senha temporária.</summary>
    public async Task<Conta> CriarContaAsync(HttpClient criador, string dominio, object usuario)
    {
        var criado = await criador.Enviar("POST", "/usuarios", usuario).Json(201);
        return await AtivarContaAsync(criado.Texto("id"), criado.Texto("email"), criado.Texto("senhaTemporaria"), dominio);
    }

    /// <summary>
    /// Retrato do que pertence a um cliente e à sua empresa, visto pelo AdminGeral: serve para provar
    /// que uma bateria de ataques não mudou nada.
    /// </summary>
    public async Task<string> FotografarAsync(EmpresaDeTeste empresa, ClienteDeTeste cliente)
    {
        var geralNoCliente = await GeralEmAsync(cliente.Id);
        var foto = new StringBuilder();

        async Task<JsonElement> Anotar(string rota)
        {
            var json = await geralNoCliente.Enviar("GET", rota).Json(200);
            foto.AppendLine(json.GetRawText());
            return json;
        }

        await Anotar($"/empresas/{empresa.Id}");
        await Anotar($"/clientes/{cliente.Id}");
        await Anotar("/unidades?tamanho=100");
        var usuarios = await Anotar($"/usuarios?clienteId={cliente.Id}&tamanho=100");
        foreach (var id in usuarios.Ids())
        {
            await Anotar($"/usuarios/{id}");
        }

        foreach (var rota in new[] { $"/empresas/{empresa.Id}/logo", $"/clientes/{cliente.Id}/logo" })
        {
            using var logo = await geralNoCliente.Enviar("GET", rota);
            foto.AppendLine($"{rota} {(int)logo.StatusCode} {logo.Headers.ETag}");
        }

        return foto.ToString();
    }

    private async Task<Conta> AtivarContaAsync(string id, string email, string temporaria, string dominio)
    {
        var login = await EntrarAsync(email, temporaria, dominio);
        var sessao = await Api.ComToken(login.Texto("accessToken"))
            .Enviar("POST", "/auth/trocar-senha", new { senhaAtual = temporaria, novaSenha = SenhaDasContas })
            .Json(200);

        return new Conta(id, email, SenhaDasContas, dominio, Api.ComToken(sessao.Texto("accessToken")), sessao);
    }

    private async Task<EmpresaDeTeste> CriarEmpresaAsync(string letra)
    {
        var nome = $"Empresa {letra.ToUpperInvariant()} {Sufixo}";
        var slug = $"empresa-{letra}-{Sufixo}";
        var dominio = $"{letra}-{Sufixo}.test";
        var criada = await Geral.Enviar("POST", "/empresas", new
        {
            nome,
            slug,
            dominio,
            administrador = new { nome = $"Admin {letra}", email = $"admin-{letra}-{Sufixo}@{letra}.test" },
        }).Json(201);

        var admin = await AtivarContaAsync(
            criada.Texto("administrador.id"),
            criada.Texto("administrador.email"),
            criada.Texto("administrador.senhaTemporaria"),
            dominio);
        await EnviarLogoAsync($"/empresas/{criada.Texto("id")}/logo");

        return new EmpresaDeTeste(criada.Texto("id"), nome, slug, dominio, admin);
    }

    private async Task<ClienteDeTeste> CriarClienteAsync(EmpresaDeTeste empresa, string letra)
    {
        var nome = $"Cliente {letra.ToUpperInvariant()} {Sufixo}";
        var slug = $"cliente-{letra}-{Sufixo}";
        var dominio = $"{letra}-{Sufixo}.rede.test";
        var cliente = await empresa.Admin.Http
            .Enviar("POST", "/clientes", new { empresaId = empresa.Id, nome, slug, dominio })
            .Json(201);
        var id = cliente.Texto("id");
        await EnviarLogoAsync($"/clientes/{id}/logo");

        var naRede = await AdminEmpresaEmAsync(empresa, id);
        var distrito = $"Distrito {letra} {Sufixo}";

        async Task<string> Unidade(int numero, string inep)
            => (await naRede.Enviar("POST", "/unidades", new { nome = $"Escola {letra}{numero}", codigoInep = inep, distrito })
                .Json(201)).Texto("id");

        var unidade1 = await Unidade(1, "11111111");
        var unidade2 = await Unidade(2, "22222222");

        var admin = await CriarContaAsync(empresa.Admin.Http, dominio, new
        {
            nome = $"Gestor {letra}",
            email = $"gestor-{letra}-{Sufixo}@rede.test",
            perfil = "AdminCliente",
            vinculos = new[] { new { clienteId = id } },
        });
        var leitor = await CriarContaAsync(admin.Http, dominio, new
        {
            nome = $"Leitor {letra}",
            email = $"leitor-{letra}-{Sufixo}@rede.test",
            perfil = "Leitor",
            vinculos = new[] { new { clienteId = id } },
        });

        return new ClienteDeTeste(id, nome, slug, dominio, distrito, unidade1, unidade2, admin, leitor);
    }

    private Task<JsonElement> EnviarLogoAsync(string rota)
        => Geral.Enviar("PUT", rota, HttpDeTeste.Arquivo(Imagens.Png(8, 8), "image/png")).Json(200);
}
