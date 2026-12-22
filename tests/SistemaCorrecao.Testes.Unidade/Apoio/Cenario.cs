using System.Reflection;
using NSubstitute;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Identidade.Application.Portas;
using SistemaCorrecao.Identidade.Application.Services;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Testes.Unidade.Apoio;

/// <summary>Repositórios substituídos e um pequeno mundo: empresa 1 com os clientes A (10) e B (11).</summary>
public sealed class Cenario
{
    public const string Senha = "S3nha-Forte-2026";

    public Cenario()
    {
        Empresa = ComId(new Empresa("Empresa X", "empresa-x", "empresa.app", null, Tema.Vazio), 1);
        ClienteA = NovoCliente(10, "Cliente A", "a.app");
        ClienteB = NovoCliente(11, "Cliente B", "b.app");

        Empresas.ObterPorIdAsync(1, default).ReturnsForAnyArgs(Empresa);
        Empresas.ObterPorDominioAsync("empresa.app", Arg.Any<CancellationToken>()).Returns(Empresa);
        foreach (var cliente in new[] { ClienteA, ClienteB })
        {
            Clientes.ObterAsync(cliente.PublicId, Arg.Any<CancellationToken>()).Returns(cliente);
            Clientes.ObterPorIdAsync(cliente.Id, Arg.Any<CancellationToken>()).Returns(cliente);
            Clientes.ObterPorDominioAsync(cliente.Dominio!, Arg.Any<CancellationToken>()).Returns(cliente);
        }

        Vinculos.ListarAsync(default, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<VinculoDetalhado>>([]));
        Hash.Verificar(default!, default!).ReturnsForAnyArgs(c => c.ArgAt<string>(1) == Senha);
        Hash.Gerar(default!).ReturnsForAnyArgs("hash-novo");
        Tokens.EmitirAccess(default!).ReturnsForAnyArgs(_ => new AccessEmitido("access", Guid.NewGuid().ToString(), Agora.AddMinutes(15)));
        Tokens.GerarRefresh().Returns(_ => "r1_" + Guid.NewGuid().ToString("N"));
        Sessoes.ConsumirAsync(default, default!, default).ReturnsForAnyArgs(true);
        UnidadeDeTrabalho.EmTransacaoAsync(Arg.Any<Func<Task<bool>>>(), Arg.Any<CancellationToken>())
            .Returns(c => c.ArgAt<Func<Task<bool>>>(0)());
    }

    public DateTime Agora { get; } = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    public Empresa Empresa { get; }

    public Cliente ClienteA { get; }

    public Cliente ClienteB { get; }

    public IUsuarioRepositorio Usuarios { get; } = Substitute.For<IUsuarioRepositorio>();

    public IVinculoRepositorio Vinculos { get; } = Substitute.For<IVinculoRepositorio>();

    public ISessaoRepositorio Sessoes { get; } = Substitute.For<ISessaoRepositorio>();

    public ITentativaLoginRepositorio Tentativas { get; } = Substitute.For<ITentativaLoginRepositorio>();

    public IEmpresaRepositorio Empresas { get; } = Substitute.For<IEmpresaRepositorio>();

    public IClienteRepositorio Clientes { get; } = Substitute.For<IClienteRepositorio>();

    public IUnidadeRepositorio Unidades { get; } = Substitute.For<IUnidadeRepositorio>();

    public IHashSenha Hash { get; } = Substitute.For<IHashSenha>();

    public ITokenService Tokens { get; } = Substitute.For<ITokenService>();

    public IRegistroAuditoria Auditoria { get; } = Substitute.For<IRegistroAuditoria>();

    public IUnidadeDeTrabalho UnidadeDeTrabalho { get; } = Substitute.For<IUnidadeDeTrabalho>();

    public ISequenciaTenant Sequencias { get; } = SequenciaDeTeste();

    public ContextoAtual Contexto { get; } = new();

    private static ISequenciaTenant SequenciaDeTeste()
    {
        var sequencias = Substitute.For<ISequenciaTenant>();
        sequencias.ProximoAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(1);
        return sequencias;
    }

    public AutenticacaoService Autenticacao => new(
        Usuarios, Vinculos, Sessoes, Tentativas, Empresas, Clientes, Unidades, Hash, Tokens,
        Auditoria, UnidadeDeTrabalho, Contexto, new RelogioFixo(Agora));

    public UsuarioService UsuarioService => new(
        Usuarios, Vinculos, Sessoes, Tentativas, Empresas, Clientes, Unidades, Hash,
        Auditoria, UnidadeDeTrabalho, Contexto, new RelogioFixo(Agora));

    public Cliente NovoCliente(long id, string nome, string dominio, long empresaId = 1)
    {
        var cliente = ComId(new Cliente(empresaId, nome, $"slug-{id}", dominio, Tema.Vazio), id);
        Definir(cliente, nameof(Cliente.Empresa), Empresa);
        return cliente;
    }

    public Usuario NovoUsuario(long id, Perfil perfil, params Cliente[] vinculos)
    {
        var usuario = ComId(new Usuario(perfil == Perfil.AdminGeral ? null : 1, $"Usuario {id}", $"u{id}@x.com", perfil, "hash"), id);
        Usuarios.ObterAsync(usuario.PublicId, Arg.Any<CancellationToken>()).Returns(usuario);
        Usuarios.ObterPorIdAsync(id, Arg.Any<CancellationToken>()).Returns(usuario);
        Usuarios.ObterPorEmailAsync(usuario.Email, Arg.Any<CancellationToken>()).Returns(usuario);

        var detalhes = vinculos.Select(c => Vinculo(usuario, c)).ToList();
        Vinculos.ListarAsync(id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<IReadOnlyList<VinculoDetalhado>>(detalhes));
        foreach (var detalhe in detalhes)
        {
            Vinculos.ObterAsync(id, detalhe.Vinculo.ClienteId, Arg.Any<CancellationToken>()).Returns(detalhe.Vinculo);
        }

        return usuario;
    }

    public void Autenticar(Usuario usuario, Cliente? cliente = null, long? unidadeId = null)
    {
        var token = new RefreshToken(usuario.Id, Guid.NewGuid(), "h", "jti", cliente?.Id, unidadeId, false, Agora, Agora.AddHours(12));
        Sessoes.ObterPorJtiAsync("jti", Arg.Any<CancellationToken>()).Returns(new SessaoAtual(usuario, token));
        Contexto.Definir(
            new UsuarioAtual(usuario.Id, usuario.PublicId, usuario.Perfil, usuario.EmpresaId, "jti"),
            cliente?.Id,
            unidadeId);
    }

    public static T ComId<T>(T entidade, long id)
        where T : class
    {
        Definir(entidade, "Id", id);
        return entidade;
    }

    private static VinculoDetalhado Vinculo(Usuario usuario, Cliente cliente) => new(
        new VinculoUsuarioCliente(usuario.Id, cliente.Id, null),
        cliente.PublicId, cliente.Nome, cliente.Slug, null, cliente.Ativo, null, null);

    private static void Definir(object alvo, string propriedade, object valor)
    {
        var tipo = alvo.GetType();
        PropertyInfo? info = null;
        while (info is null && tipo is not null)
        {
            info = tipo.GetProperty(propriedade, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            tipo = info is null ? tipo.BaseType : tipo;
        }

        info!.SetValue(alvo, valor);
    }

    private sealed class RelogioFixo(DateTime agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }
}
