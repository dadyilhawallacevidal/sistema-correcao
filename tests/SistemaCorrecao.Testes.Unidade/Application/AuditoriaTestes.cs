using NSubstitute;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Tenancy.Application.Services;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Application;

/// <summary>Ativar, desativar e mudar vínculo deixam rastro por qualquer caminho, não só pelo DELETE.</summary>
public class AuditoriaTestes
{
    private readonly Cenario _c = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private List<EventoAuditoria> Eventos
        => [.. _c.Auditoria.ReceivedCalls().Select(c => (EventoAuditoria)c.GetArguments()[0]!)];

    private IEnumerable<(string Tipo, string? Detalhe)> Resumo => Eventos.Select(e => (e.Tipo, e.Detalhe));

    [Theory]
    [InlineData(true, false, "desativacao")]
    [InlineData(false, true, "reativacao")]
    [InlineData(true, true, null)]
    [InlineData(true, null, null)]
    public async Task AtualizarEmpresa_MudandoAtivo_DeveAuditar(bool antes, bool? pedido, string? esperado)
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminGeral));
        _c.Empresas.ObterAsync(_c.Empresa.PublicId, Arg.Any<CancellationToken>()).Returns(_c.Empresa);
        if (!antes)
        {
            _c.Empresa.Desativar();
        }

        var servico = new EmpresaService(
            _c.Empresas, Substitute.For<ICriadorDeAdministradorEmpresa>(), _c.Auditoria, _c.UnidadeDeTrabalho, _c.Contexto);
        await servico.AtualizarAsync(
            _c.Empresa.PublicId, new AtualizarEmpresaRequest("Empresa X", null, "empresa.app", null, null, pedido), Ct);

        Assert.Equal(Esperado(esperado, "empresa"), Resumo);
    }

    [Theory]
    [InlineData(true, false, "desativacao")]
    [InlineData(false, true, "reativacao")]
    [InlineData(true, null, null)]
    public async Task AtualizarCliente_MudandoAtivo_DeveAuditar(bool antes, bool? pedido, string? esperado)
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        if (!antes)
        {
            _c.ClienteA.Desativar();
        }

        var servico = new ClienteService(_c.Clientes, _c.Empresas, _c.Auditoria, _c.UnidadeDeTrabalho, _c.Contexto);
        await servico.AtualizarAsync(
            _c.ClienteA.PublicId, new AtualizarClienteRequest(null, "Cliente A", null, "a.app", null, pedido), Ct);

        Assert.Equal(Esperado(esperado, "cliente"), Resumo);
    }

    [Theory]
    [InlineData(true, false, "desativacao")]
    [InlineData(false, true, "reativacao")]
    [InlineData(false, false, null)]
    public async Task AtualizarUnidade_MudandoAtivo_DeveAuditar(bool antes, bool? pedido, string? esperado)
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminCliente, _c.ClienteA), _c.ClienteA);
        var unidade = Cenario.ComId(new UnidadeEscolar(10, "E.M. Um", null, null), 6);
        _c.Unidades.ObterAsync(unidade.PublicId, Arg.Any<CancellationToken>()).Returns(unidade);
        if (!antes)
        {
            unidade.Desativar();
        }

        var servico = new UnidadeService(_c.Unidades, _c.Auditoria, _c.UnidadeDeTrabalho, _c.Sequencias, _c.Contexto);
        await servico.AtualizarAsync(unidade.PublicId, new SalvarUnidadeRequest("E.M. Um", null, null, pedido), Ct);

        Assert.Equal(Esperado(esperado, "unidade"), Resumo);
    }

    [Fact]
    public async Task AtualizarUsuario_Reativando_DeveAuditar()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        var leitor = _c.NovoUsuario(2, Perfil.Leitor, _c.ClienteA);
        leitor.Desativar();

        await _c.UsuarioService.AtualizarAsync(
            leitor.PublicId, new AtualizarUsuarioRequest("Usuario 2", "u2@x.com", "Leitor", true, null), Ct);

        Assert.Equal([("reativacao", "usuario")], Resumo);
    }

    [Fact]
    public async Task AtualizarUsuario_PromovidoAPerfilSemVinculo_DeveAuditarCadaVinculoRemovido()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        var operador = _c.NovoUsuario(2, Perfil.Operador, _c.ClienteA, _c.ClienteB);

        await _c.UsuarioService.AtualizarAsync(
            operador.PublicId, new AtualizarUsuarioRequest("Usuario 2", "u2@x.com", "AdminEmpresa", null, null), Ct);

        Assert.Equal([("remocao", "vinculo"), ("remocao", "vinculo")], Resumo);
        Assert.Equal([(long?)10, 11], Eventos.Select(e => e.ClienteId));
    }

    [Fact]
    public async Task RemoverVinculo_DeveAuditar()
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        var operador = _c.NovoUsuario(2, Perfil.Operador, _c.ClienteA);

        await _c.UsuarioService.RemoverVinculoAsync(operador.PublicId, _c.ClienteA.PublicId, Ct);

        var evento = Assert.Single(Eventos);
        Assert.Equal(("remocao", "vinculo", (long?)10, "u2@x.com"), (evento.Tipo, evento.Detalhe, evento.ClienteId, evento.Email));
    }

    [Theory]
    [InlineData(false, false, "criacao")]
    [InlineData(true, true, "alteracao")]
    [InlineData(true, false, null)]
    public async Task DefinirVinculo_DeveAuditarSoOQueMudou(bool jaExiste, bool comUnidade, string? esperado)
    {
        _c.Autenticar(_c.NovoUsuario(1, Perfil.AdminEmpresa));
        var operador = _c.NovoUsuario(2, Perfil.Operador, jaExiste ? [_c.ClienteA] : []);
        var unidade = Cenario.ComId(new UnidadeEscolar(10, "E.M. Um", null, null), 6);
        _c.Unidades.ObterDoClienteAsync(10, unidade.PublicId, Arg.Any<CancellationToken>()).Returns(unidade);
        // O serviço relê o vínculo gravado para responder.
        var gravado = new SistemaCorrecao.Identidade.Domain.VinculoDetalhado(
            new SistemaCorrecao.Identidade.Domain.VinculoUsuarioCliente(2, 10, null),
            _c.ClienteA.PublicId, "Cliente A", "slug-10", null, true, null, null);
        _c.Vinculos.ListarAsync(2, Arg.Any<CancellationToken>()).Returns([gravado]);

        await _c.UsuarioService.DefinirVinculoAsync(
            operador.PublicId, _c.ClienteA.PublicId, new DefinirVinculoRequest(comUnidade ? unidade.PublicId : null), Ct);

        Assert.Equal(Esperado(esperado, "vinculo"), Resumo);
    }

    private static (string, string?)[] Esperado(string? tipo, string detalhe) => tipo is null ? [] : [(tipo, detalhe)];
}
