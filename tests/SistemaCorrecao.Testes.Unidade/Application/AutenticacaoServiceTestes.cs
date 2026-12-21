using NSubstitute;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Application;

public class AutenticacaoServiceTestes
{
    private readonly Cenario _c = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static LoginRequest Login(string email, string dominio = "empresa.app", string senha = Cenario.Senha)
        => new(email, senha, dominio, false);

    [Theory]
    [InlineData("ninguem@x.com", "empresa.app", Cenario.Senha)]
    [InlineData("u1@x.com", "empresa.app", "Senha-Errada-1")]
    [InlineData("u1@x.com", "outra-marca.app", Cenario.Senha)]
    [InlineData("u1@x.com", "b.app", Cenario.Senha)]
    public async Task LoginAsync_ComCredencialOuDominioErrado_DeveResponderIgualEContarAFalha(string email, string dominio, string senha)
    {
        _c.NovoUsuario(1, Perfil.Leitor, _c.ClienteA);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => _c.Autenticacao.LoginAsync(Login(email, dominio, senha), Ct));

        Assert.Equal("credenciais-invalidas", erro.Codigo);
        await _c.Tentativas.Received(1).RegistrarFalhaAsync(email, _c.Agora, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LoginAsync_ComEmailBloqueado_DeveResponderMuitasTentativasSemConferirSenha()
    {
        _c.Tentativas.ObterBloqueioAsync("u1@x.com", Arg.Any<CancellationToken>()).Returns(_c.Agora.AddMinutes(10));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => _c.Autenticacao.LoginAsync(Login("u1@x.com"), Ct));

        Assert.Equal(429, erro.Status);
        Assert.Equal(TimeSpan.FromMinutes(10), erro.TentarNovamenteEm);
        _c.Hash.DidNotReceiveWithAnyArgs().Verificar(default!, default!);
    }

    [Fact]
    public async Task LoginAsync_UsuarioInativo_DeveRecusarSomenteComASenhaCorreta()
    {
        _c.NovoUsuario(1, Perfil.Leitor, _c.ClienteA).Desativar();

        var comSenhaErrada = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.Autenticacao.LoginAsync(Login("u1@x.com", senha: "Errada-12345"), Ct));
        var comSenhaCerta = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.Autenticacao.LoginAsync(Login("u1@x.com"), Ct));

        Assert.Equal("credenciais-invalidas", comSenhaErrada.Codigo);
        Assert.Equal("usuario-inativo", comSenhaCerta.Codigo);
    }

    [Fact]
    public async Task LoginAsync_ComEmpresaInativa_DeveRecusar()
    {
        _c.NovoUsuario(1, Perfil.Leitor, _c.ClienteA);
        _c.Empresa.Desativar();

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => _c.Autenticacao.LoginAsync(Login("u1@x.com"), Ct));

        Assert.Equal("empresa-inativa", erro.Codigo);
    }

    [Fact]
    public async Task LoginAsync_ComUmVinculo_DeveEntrarDiretoNele()
    {
        _c.NovoUsuario(1, Perfil.Operador, _c.ClienteA);

        var resposta = await _c.Autenticacao.LoginAsync(Login("u1@x.com"), Ct);

        Assert.Equal(_c.ClienteA.PublicId, resposta.ClienteAtivo!.Id);
        Assert.False(resposta.RequerSelecaoCliente);
        Assert.True(resposta.TrocaSenhaObrigatoria);
    }

    [Fact]
    public async Task LoginAsync_ComVariosVinculos_DevePedirSelecaoSemCliente()
    {
        _c.NovoUsuario(1, Perfil.Operador, _c.ClienteA, _c.ClienteB);

        var resposta = await _c.Autenticacao.LoginAsync(Login("u1@x.com"), Ct);

        Assert.Null(resposta.ClienteAtivo);
        Assert.True(resposta.RequerSelecaoCliente);
    }

    [Fact]
    public async Task LoginAsync_PeloDominioDeUmCliente_DeveFixarOCliente()
    {
        _c.NovoUsuario(1, Perfil.Operador, _c.ClienteA, _c.ClienteB);

        var resposta = await _c.Autenticacao.LoginAsync(Login("u1@x.com", "b.app"), Ct);

        Assert.Equal(_c.ClienteB.PublicId, resposta.ClienteAtivo!.Id);
    }

    [Theory]
    [InlineData(false, 12)]
    [InlineData(true, 168)]
    public async Task LoginAsync_ConformeManterConectado_DeveDefinirAValidadeDoRefresh(bool manter, int horas)
    {
        _c.NovoUsuario(1, Perfil.Leitor, _c.ClienteA);

        var resposta = await _c.Autenticacao.LoginAsync(Login("u1@x.com") with { ManterConectado = manter }, Ct);

        Assert.Equal(_c.Agora.AddHours(horas), resposta.RefreshExpiraEm);
    }

    [Fact]
    public async Task RefreshAsync_ComTokenJaConsumido_DeveRevogarASessaoInteira()
    {
        var sessao = Guid.NewGuid();
        var token = new RefreshToken(1, sessao, "h", "jti", null, null, false, _c.Agora.AddHours(-1), _c.Agora.AddHours(1));
        typeof(RefreshToken).GetProperty(nameof(RefreshToken.SubstituidoPor))!.SetValue(token, "outro");
        _c.Sessoes.ObterPorHashAsync(default!, default).ReturnsForAnyArgs(token);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.Autenticacao.RefreshAsync(new RefreshRequest("r1_x"), Ct));

        Assert.Equal("refresh-invalido", erro.Codigo);
        await _c.Sessoes.Received(1).RevogarSessaoAsync(sessao, _c.Agora, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrocarClienteAsync_SemVinculo_DeveResponderClienteNaoPermitido()
    {
        var usuario = _c.NovoUsuario(1, Perfil.Operador, _c.ClienteA);
        _c.Autenticar(usuario, _c.ClienteA);

        var semVinculo = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.Autenticacao.TrocarClienteAsync(new TrocarClienteRequest(_c.ClienteB.PublicId), Ct));
        var inexistente = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.Autenticacao.TrocarClienteAsync(new TrocarClienteRequest(Guid.NewGuid()), Ct));

        Assert.Equal("cliente-nao-permitido", semVinculo.Codigo);
        Assert.Equal("cliente-nao-permitido", inexistente.Codigo);
    }
}
