using NSubstitute;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Application;

public class UsuarioServiceTestes
{
    private readonly Cenario _c = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<ErroAplicacaoException> Falha(Func<Task> acao)
        => await Assert.ThrowsAsync<ErroAplicacaoException>(acao);

    [Fact]
    public async Task CriarAsync_PerfilAcimaDoPermitido_DeveFalharNaValidacao()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);

        var erro = await Falha(() => _c.UsuarioService.CriarAsync(
            new CriarUsuarioRequest(null, "Novo Usuario", "novo@x.com", "AdminEmpresa", null, null), Ct));

        Assert.Equal(400, erro.Status);
        Assert.Contains("perfil", erro.Errors!.Keys);
    }

    [Fact]
    public async Task CriarAsync_AdminClienteVinculandoOutroCliente_DeveResponderNaoEncontrado()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);

        var erro = await Falha(() => _c.UsuarioService.CriarAsync(
            new CriarUsuarioRequest(null, "Novo Usuario", "novo@x.com", "Leitor", null, [new VinculoRequest(_c.ClienteB.PublicId, null)]), Ct));

        Assert.Equal(404, erro.Status);
    }

    [Fact]
    public async Task CriarAsync_VinculosEmPerfilQueNaoAceita_DeveFalhar()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));

        var erro = await Falha(() => _c.UsuarioService.CriarAsync(
            new CriarUsuarioRequest(null, "Novo Usuario", "novo@x.com", "AdminEmpresa", null, [new VinculoRequest(_c.ClienteA.PublicId, null)]), Ct));

        Assert.Contains("vinculos", erro.Errors!.Keys);
    }

    [Fact]
    public async Task CriarAsync_ComEmpresaDeOutro_DeveNegarAcesso()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));

        var erro = await Falha(() => _c.UsuarioService.CriarAsync(
            new CriarUsuarioRequest(Guid.NewGuid(), "Novo Usuario", "novo@x.com", "Leitor", null, null), Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
    }

    [Theory]
    [InlineData("AdminCliente", null)]
    [InlineData("Leitor", false)]
    public async Task AtualizarAsync_ProprioPerfilOuAtivo_DeveNegarAcesso(string perfil, bool? ativo)
    {
        var eu = _c.NovoUsuario(1, Perfil.Leitor, _c.ClienteA);
        _c.Autenticar(eu, _c.ClienteA);

        var erro = await Falha(() => _c.UsuarioService.AtualizarAsync(
            eu.PublicId, new AtualizarUsuarioRequest("Usuario 1", "u1@x.com", perfil, ativo, null), Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
    }

    [Fact]
    public async Task RedefinirSenhaAsync_AdminClienteEmUsuarioQueAtendeOutroCliente_DeveNegarAcesso()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);
        var operador = _c.NovoUsuario(2, Perfil.Operador, _c.ClienteA, _c.ClienteB);

        var erro = await Falha(() => _c.UsuarioService.RedefinirSenhaAsync(operador.PublicId, Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
        Assert.Equal("hash", operador.SenhaHash);
    }

    [Fact]
    public async Task RedefinirSenhaAsync_AdminClienteEmUsuarioSoDoCliente_DeveGerarTemporariaERevogarSessoes()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);
        var leitor = _c.NovoUsuario(2, Perfil.Leitor, _c.ClienteA);

        var resposta = await _c.UsuarioService.RedefinirSenhaAsync(leitor.PublicId, Ct);

        Assert.StartsWith("Tmp-", resposta.SenhaTemporaria);
        Assert.True(leitor.TrocaSenhaObrigatoria);
        await _c.Sessoes.Received(1).RevogarDoUsuarioAsync(2, _c.Agora, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ObterAsync_AdminClienteEmUsuarioDeOutroCliente_DeveResponderNaoEncontrado()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);
        var deB = _c.NovoUsuario(2, Perfil.Leitor, _c.ClienteB);

        var erro = await Falha(() => _c.UsuarioService.ObterAsync(deB.PublicId, Ct));

        Assert.Equal(404, erro.Status);
    }

    [Fact]
    public async Task DesativarAsync_AdminClienteRestritoAUnidade_DeveNegarEscrita()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA, unidadeId: 5);
        var leitor = _c.NovoUsuario(2, Perfil.Leitor, _c.ClienteA);

        var erro = await Falha(() => _c.UsuarioService.DesativarAsync(leitor.PublicId, Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
        Assert.True(leitor.Ativo);
    }

    [Fact]
    public async Task ListarPerfis_AdminCliente_DeveTrazerOsQuePodeConcederDoMaiorParaOMenor()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);

        var perfis = _c.UsuarioService.ListarPerfis();

        Assert.Equal(["AdminCliente", "Operador", "Leitor"], perfis.Select(p => p.Codigo));
        await Task.CompletedTask;
    }
}
