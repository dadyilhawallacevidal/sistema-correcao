using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Testes.Integracao;

public sealed class AutenticacaoTestes(ApiFixture api) : TesteDeApi(api)
{
    private Task<JsonElement> Login(string email, string senha, string? dominio, int esperado)
        => Api.Anonimo().Enviar("POST", "/auth/login", new { email, senha, dominio }).Json(esperado);

    private Task<JsonElement> Refresh(string refreshToken, int esperado)
        => Api.Anonimo().Enviar("POST", "/auth/refresh", new { refreshToken }).Json(esperado);

    [Fact]
    public void Token_traz_os_claims_do_contrato()
    {
        var claims = HttpDeTeste.ClaimsDe(M.A1.Admin.AccessToken);

        Assert.Equal(M.A1.Admin.Id, claims.Texto("sub"));
        Assert.Equal("AdminCliente", claims.Texto("perfil"));
        Assert.Equal(M.X.Id, claims.Texto("empresa_id"));
        Assert.Equal(M.A1.Id, claims.Texto("cliente_id"));
        Assert.Equal(900, claims.GetProperty("exp").GetInt64() - claims.GetProperty("iat").GetInt64());
        foreach (var nome in new[] { "nome", "iss", "aud", "jti" })
        {
            Assert.True(claims.TryGetProperty(nome, out _), nome);
        }

        Assert.False(claims.TryGetProperty("unidade_id", out _));
        Assert.False(claims.TryGetProperty("troca_senha", out _));
    }

    [Fact]
    public async Task Senha_temporaria_so_libera_me_trocar_senha_e_logout()
    {
        var criado = await M.X.Admin.Http.Enviar("POST", "/usuarios", new
        {
            nome = "Recém-criado",
            email = $"novo-{M.Sufixo}@x.test",
            perfil = "Leitor",
            vinculos = new[] { new { clienteId = M.A1.Id } },
        }).Json(201);

        var login = await Login(criado.Texto("email"), criado.Texto("senhaTemporaria"), M.A1.Dominio, 200);
        Assert.True(login.GetProperty("trocaSenhaObrigatoria").GetBoolean());
        Assert.Equal("true", HttpDeTeste.ClaimsDe(login.Texto("accessToken")).Texto("troca_senha"));
        var http = Api.ComToken(login.Texto("accessToken"));

        var negado = await http.Enviar("GET", "/unidades").Json(403);
        Assert.Equal("troca-senha-obrigatoria", negado.Texto("codigo"));
        await http.Enviar("POST", "/auth/trocar-cliente", new { clienteId = M.A1.Id }).Json(403);
        await http.Enviar("GET", "/auth/me").Json(200);

        var fraca = await http.Enviar("POST", "/auth/trocar-senha",
            new { senhaAtual = criado.Texto("senhaTemporaria"), novaSenha = "curta" }).Json(400);
        Assert.True(fraca.GetProperty("errors").TryGetProperty("novaSenha", out _));
        await http.Enviar("POST", "/auth/trocar-senha",
            new { senhaAtual = "Errada-2026-x", novaSenha = "Nova-Senha-2026" }).Json(401);

        var nova = await http.Enviar("POST", "/auth/trocar-senha",
            new { senhaAtual = criado.Texto("senhaTemporaria"), novaSenha = "Nova-Senha-2026" }).Json(200);
        Assert.False(nova.GetProperty("trocaSenhaObrigatoria").GetBoolean());
        await Api.ComToken(nova.Texto("accessToken")).Enviar("GET", "/unidades").Json(200);
        await Refresh(login.Texto("refreshToken"), 401);
    }

    [Fact]
    public async Task Email_inexistente_e_senha_errada_respondem_igual()
    {
        var errada = await Login(M.A1.Leitor.Email, "Senha-Errada-2026", M.A1.Dominio, 401);
        var inexistente = await Login($"ninguem-{M.Sufixo}@x.test", "Senha-Errada-2026", M.A1.Dominio, 401);

        Assert.Equal("credenciais-invalidas", errada.Texto("codigo"));
        foreach (var campo in new[] { "type", "title", "codigo", "instance" })
        {
            Assert.Equal(errada.Texto(campo), inexistente.Texto(campo));
        }
    }

    [Fact]
    public async Task Cinco_falhas_bloqueiam_o_email_por_quinze_minutos()
    {
        for (var i = 0; i < 5; i++)
        {
            await Login(M.A1.Leitor.Email, "Senha-Errada-2026", M.A1.Dominio, 401);
        }

        using var resposta = await Api.Anonimo().Enviar("POST", "/auth/login",
            new { email = M.A1.Leitor.Email, senha = M.A1.Leitor.Senha, dominio = M.A1.Dominio });

        Assert.Equal(429, (int)resposta.StatusCode);
        Assert.InRange(resposta.Headers.RetryAfter!.Delta!.Value, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
        Assert.Contains("muitas-tentativas", await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Theory]
    [InlineData("sem-dominio")]
    [InlineData("outra-empresa")]
    [InlineData("outro-cliente")]
    public async Task Login_fora_da_marca_do_usuario_e_recusado(string caso)
    {
        var dominio = caso switch { "outra-empresa" => M.Y.Dominio, "outro-cliente" => M.A2.Dominio, _ => null };

        var recusado = await Login(M.A1.Leitor.Email, M.A1.Leitor.Senha, dominio, 401);

        Assert.Equal("credenciais-invalidas", recusado.Texto("codigo"));
    }

    [Fact]
    public async Task Refresh_e_de_uso_unico_e_o_reuso_derruba_a_sessao()
    {
        var primeiro = M.A1.Admin.RefreshToken;
        var renovado = await Refresh(primeiro, 200);
        var http = Api.ComToken(renovado.Texto("accessToken"));
        Assert.Equal(M.A1.Id, renovado.Texto("clienteAtivo.id"));
        await http.Enviar("GET", "/unidades").Json(200);

        var reuso = await Refresh(primeiro, 401);

        Assert.Equal("refresh-invalido", reuso.Texto("codigo"));
        await Refresh(renovado.Texto("refreshToken"), 401);
        await http.Enviar("GET", "/unidades").Json(401);
    }

    [Fact]
    public async Task Refresh_simultaneo_do_mesmo_token_nao_gera_duas_sessoes()
    {
        var token = M.A1.Admin.RefreshToken;

        var respostas = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => Api.Anonimo().Enviar("POST", "/auth/refresh", new { refreshToken = token })));

        var status = respostas.Select(r => (int)r.StatusCode).ToList();
        Assert.True(status.Count(s => s == 200) <= 1, string.Join(",", status));
        Assert.All(status, s => Assert.Contains(s, new[] { 200, 401 }));
    }

    [Fact]
    public async Task Refresh_vencido_e_recusado()
    {
        await using (var escopo = Api.Fabrica.Services.CreateAsyncScope())
        {
            var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            var usuario = await banco.Usuarios.SingleAsync(u => u.PublicId == Guid.Parse(M.A1.Leitor.Id), TestContext.Current.CancellationToken);
            await banco.RefreshTokens.Where(t => t.UsuarioId == usuario.Id).ExecuteUpdateAsync(
                s => s.SetProperty(t => t.ExpiraEm, DateTime.UtcNow.AddMinutes(-1)), TestContext.Current.CancellationToken);
        }

        await Refresh(M.A1.Leitor.RefreshToken, 401);
    }

    [Fact]
    public async Task Logout_encerra_a_sessao_e_pode_ser_repetido()
    {
        await M.A1.Leitor.Http.Enviar("POST", "/auth/logout").Json(204);
        await M.A1.Leitor.Http.Enviar("POST", "/auth/logout").Json(204);

        await M.A1.Leitor.Http.Enviar("GET", "/auth/me").Json(401);
        await Refresh(M.A1.Leitor.RefreshToken, 401);
    }

    [Fact]
    public async Task Quem_tem_varios_clientes_escolhe_e_a_troca_invalida_os_tokens_anteriores()
    {
        var login = await Login(M.Multi.Email, M.Multi.Senha, M.X.Dominio, 200);
        Assert.True(login.GetProperty("requerSelecaoCliente").GetBoolean());
        Assert.Equal(JsonValueKind.Null, login.GetProperty("clienteAtivo").ValueKind);
        var semCliente = Api.ComToken(login.Texto("accessToken"));
        var negado = await semCliente.Enviar("GET", "/unidades").Json(403);
        Assert.Equal("cliente-ativo-obrigatorio", negado.Texto("codigo"));

        var eu = await semCliente.Enviar("GET", "/auth/me").Json(200);
        Assert.Equal([M.A1.Id, M.A2.Id], eu.GetProperty("clientesDisponiveis").EnumerateArray().Select(c => c.Texto("id")));

        var troca = await semCliente.Enviar("POST", "/auth/trocar-cliente", new { clienteId = M.A2.Id }).Json(200);
        Assert.Equal(M.A2.Id, HttpDeTeste.ClaimsDe(troca.Texto("accessToken")).Texto("cliente_id"));
        await Api.ComToken(troca.Texto("accessToken")).Enviar("GET", "/unidades").Json(200);

        await semCliente.Enviar("GET", "/auth/me").Json(401);
        var recusado = await Api.ComToken(troca.Texto("accessToken"))
            .Enviar("POST", "/auth/trocar-cliente", new { clienteId = Guid.NewGuid() }).Json(403);
        Assert.Equal("cliente-nao-permitido", recusado.Texto("codigo"));
    }

    [Fact]
    public async Task Empresa_desativada_bloqueia_login_e_refresh()
    {
        await M.Geral.Enviar("DELETE", $"/empresas/{M.Y.Id}").Json(204);

        var login = await Login(M.B.Leitor.Email, M.B.Leitor.Senha, M.B.Dominio, 403);
        Assert.Equal("empresa-inativa", login.Texto("codigo"));
        await Refresh(M.B.Leitor.RefreshToken, 401);
    }

    [Fact]
    public async Task Usuario_desativado_perde_a_sessao_na_hora()
    {
        await M.X.Admin.Http.Enviar("DELETE", $"/usuarios/{M.A1.Leitor.Id}").Json(204);

        await M.A1.Leitor.Http.Enviar("GET", "/auth/me").Json(401);
        await Refresh(M.A1.Leitor.RefreshToken, 401);
        var login = await Login(M.A1.Leitor.Email, M.A1.Leitor.Senha, M.A1.Dominio, 403);
        Assert.Equal("usuario-inativo", login.Texto("codigo"));
    }

    [Fact]
    public async Task Cliente_desativado_nao_renova_sessao_nem_pode_ser_escolhido()
    {
        await M.X.Admin.Http.Enviar("DELETE", $"/clientes/{M.A1.Id}").Json(204);

        await Refresh(M.A1.Admin.RefreshToken, 401);
        await M.X.Admin.Http.Enviar("POST", "/auth/trocar-cliente", new { clienteId = M.A1.Id }).Json(403);
    }

    [Fact]
    public async Task Redefinir_senha_revoga_sessoes_e_exige_troca()
    {
        var resposta = await M.A1.Admin.Http.Enviar("POST", $"/usuarios/{M.A1.Leitor.Id}/redefinir-senha").Json(200);

        await M.A1.Leitor.Http.Enviar("GET", "/auth/me").Json(401);
        await Refresh(M.A1.Leitor.RefreshToken, 401);
        await Login(M.A1.Leitor.Email, M.A1.Leitor.Senha, M.A1.Dominio, 401);
        var login = await Login(M.A1.Leitor.Email, resposta.Texto("senhaTemporaria"), M.A1.Dominio, 200);
        Assert.True(login.GetProperty("trocaSenhaObrigatoria").GetBoolean());
    }

    [Theory]
    [InlineData("outra-chave-qualquer-com-mais-de-trinta-e-dois-bytes", 15)]
    [InlineData(ApiFixture.ChaveJwt, -5)]
    public async Task Token_forjado_ou_vencido_e_recusado(string chave, int minutos)
    {
        var claims = HttpDeTeste.ClaimsDe(M.A1.Admin.AccessToken);
        var agora = DateTime.UtcNow;
        var forjado = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = claims.Texto("iss"),
            Audience = claims.Texto("aud"),
            IssuedAt = agora.AddMinutes(-30),
            NotBefore = agora.AddMinutes(-30),
            Expires = agora.AddMinutes(minutos),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = claims.Texto("sub"),
                ["jti"] = claims.Texto("jti"),
                ["perfil"] = "AdminGeral",
            },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(chave)), SecurityAlgorithms.HmacSha256),
        });

        await Api.ComToken(forjado).Enviar("GET", "/auth/me").Json(401);
    }

    [Fact]
    public async Task Eventos_de_seguranca_sao_auditados()
    {
        await Login(M.A1.Leitor.Email, "Senha-Errada-2026", M.A1.Dominio, 401);
        await M.A1.Leitor.Http.Enviar("GET", "/usuarios").Json(403);
        await M.Multi.Http.Enviar("POST", "/auth/trocar-cliente", new { clienteId = M.A2.Id }).Json(200);

        await using var escopo = Api.Fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var leitor = await banco.Usuarios.SingleAsync(u => u.PublicId == Guid.Parse(M.A1.Leitor.Id), TestContext.Current.CancellationToken);
        var multi = await banco.Usuarios.SingleAsync(u => u.PublicId == Guid.Parse(M.Multi.Id), TestContext.Current.CancellationToken);
        var eventos = await banco.Auditoria
            .Where(a => a.UsuarioId == leitor.Id || a.UsuarioId == multi.Id)
            .Select(a => new { a.UsuarioId, a.Tipo })
            .ToListAsync(TestContext.Current.CancellationToken);

        var doLeitor = eventos.Where(e => e.UsuarioId == leitor.Id).Select(e => e.Tipo).ToList();
        Assert.Contains(TiposAuditoria.Login, doLeitor);
        Assert.Contains(TiposAuditoria.LoginFalhou, doLeitor);
        Assert.Contains(TiposAuditoria.AcessoNegado, doLeitor);
        Assert.Contains(TiposAuditoria.TrocaCliente, eventos.Where(e => e.UsuarioId == multi.Id).Select(e => e.Tipo));
    }

    [Fact]
    public async Task Mudar_a_unidade_do_vinculo_derruba_na_hora_as_sessoes_naquele_cliente()
    {
        var conta = M.A1.Leitor;
        var rota = $"/usuarios/{conta.Id}/vinculos/{M.A1.Id}";

        // Restringir, mover e ampliar: o token emitido antes não vale mais.
        var sessao = (conta.Http, conta.RefreshToken);
        foreach (var unidadeId in new[] { M.A1.Unidade1, M.A1.Unidade2, null })
        {
            await M.X.Admin.Http.Enviar("PUT", rota, new { unidadeId }).Json(200);

            await sessao.Http.Enviar("GET", "/unidades").Json(401);
            await Refresh(sessao.RefreshToken, 401);

            var login = await Login(conta.Email, conta.Senha, M.A1.Dominio, 200);
            sessao = (Api.ComToken(login.Texto("accessToken")), login.Texto("refreshToken"));
            await sessao.Http.Enviar("GET", "/unidades").Json(200);
        }

        // Regravar a mesma unidade não derruba ninguém.
        await M.X.Admin.Http.Enviar("PUT", rota, new { unidadeId = (string?)null }).Json(200);
        await sessao.Http.Enviar("GET", "/unidades").Json(200);
    }

    [Fact]
    public async Task Mudar_o_vinculo_de_um_cliente_nao_derruba_a_sessao_em_outro()
    {
        var emA2 = await M.EmClienteAsync(M.Multi.Email, M.Multi.Senha, M.Multi.Dominio, M.A2.Id);

        await M.X.Admin.Http.Enviar("PUT", $"/usuarios/{M.Multi.Id}/vinculos/{M.A1.Id}", new { unidadeId = M.A1.Unidade1 }).Json(200);

        await emA2.Enviar("GET", "/unidades").Json(200);
        await M.Multi.Http.Enviar("GET", "/unidades").Json(401);
    }
}
