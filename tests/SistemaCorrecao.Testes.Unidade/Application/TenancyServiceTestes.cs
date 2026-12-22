using NSubstitute;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Tenancy.Application.Services;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Application;

public class TenancyServiceTestes
{
    private readonly Cenario _c = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private EmpresaService Empresas => new(
        _c.Empresas, Substitute.For<ICriadorDeAdministradorEmpresa>(), _c.Auditoria, _c.UnidadeDeTrabalho, _c.Contexto);

    private ClienteService Clientes => new(_c.Clientes, _c.Empresas, _c.Auditoria, _c.UnidadeDeTrabalho, _c.Contexto);

    private UnidadeService Unidades => new(_c.Unidades, _c.Auditoria, _c.UnidadeDeTrabalho, _c.Sequencias, _c.Contexto);

    private static AtualizarEmpresaRequest Atualizacao(string? slug = null, bool? ativo = null)
        => new("Empresa X", slug, "empresa.app", null, null, ativo);

    [Fact]
    public async Task AtualizarEmpresa_AdminEmpresaMudandoAtivo_DeveNegarAcesso()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        _c.Empresas.ObterAsync(_c.Empresa.PublicId, Arg.Any<CancellationToken>()).Returns(_c.Empresa);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Empresas.AtualizarAsync(_c.Empresa.PublicId, Atualizacao(ativo: false), Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
        Assert.True(_c.Empresa.Ativo);
    }

    [Fact]
    public async Task AtualizarEmpresa_ComSlugDiferente_DeveFalharNaValidacao()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminGeral));
        _c.Empresas.ObterAsync(_c.Empresa.PublicId, Arg.Any<CancellationToken>()).Returns(_c.Empresa);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Empresas.AtualizarAsync(_c.Empresa.PublicId, Atualizacao(slug: "outro"), Ct));

        Assert.Contains("slug", erro.Errors!.Keys);
    }

    [Fact]
    public async Task ObterEmpresa_DeOutraEmpresa_DeveResponderNaoEncontrado()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        var outra = Cenario.ComId(new Empresa("Empresa Y", "empresa-y", null, null, Tema.Vazio), 2);
        _c.Empresas.ObterAsync(outra.PublicId, Arg.Any<CancellationToken>()).Returns(outra);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => Empresas.ObterAsync(outra.PublicId, Ct));

        Assert.Equal(404, erro.Status);
    }

    [Fact]
    public async Task CriarCliente_AdminEmpresaParaOutraEmpresa_DeveNegarAcesso()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Clientes.CriarAsync(new CriarClienteRequest(Guid.NewGuid(), "Cliente C", "cliente-c", null, null, null), Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
    }

    [Fact]
    public async Task CriarCliente_ComDominioEmUso_DeveResponderDuplicado()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        _c.Empresas.DominioEmUsoAsync("empresa.app", null, null, Arg.Any<CancellationToken>()).Returns(true);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Clientes.CriarAsync(new CriarClienteRequest(null, "Cliente C", "cliente-c", "EMPRESA.app", null, null), Ct));

        Assert.Equal("duplicado", erro.Codigo);
    }

    [Fact]
    public async Task CriarUnidade_ComEscopoDeUnidade_DeveNegarAcesso()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA, unidadeId: 5);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Unidades.CriarAsync(new SalvarUnidadeRequest("E.M. Nova", null, null, null), Ct));

        Assert.Equal("acesso-negado", erro.Codigo);
    }

    [Fact]
    public async Task ListarUnidades_SemClienteAtivo_DeveExigirCliente()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => Unidades.ListarAsync(new FiltroUnidadesRequest(), Ct));

        Assert.Equal("cliente-ativo-obrigatorio", erro.Codigo);
    }

    [Fact]
    public async Task ObterUnidade_ForaDoEscopoDeUnidade_DeveResponderNaoEncontrado()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.Leitor, _c.ClienteA), _c.ClienteA, unidadeId: 5);
        var outra = Cenario.ComId(new UnidadeEscolar(10, "E.M. Outra", null, null), 6);
        _c.Unidades.ObterAsync(outra.PublicId, Arg.Any<CancellationToken>()).Returns(outra);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => Unidades.ObterAsync(outra.PublicId, Ct));

        Assert.Equal(404, erro.Status);
    }
}
