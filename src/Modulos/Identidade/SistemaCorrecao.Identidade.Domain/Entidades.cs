using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Identidade.Domain;

/// <summary>Liga usuário a cliente e, opcionalmente, restringe a uma unidade.</summary>
public sealed class VinculoUsuarioCliente : Entidade
{
    public VinculoUsuarioCliente(long usuarioId, long clienteId, long? unidadeId)
    {
        UsuarioId = usuarioId;
        ClienteId = clienteId;
        UnidadeId = unidadeId;
    }

    private VinculoUsuarioCliente()
    {
    }

    public long UsuarioId { get; private set; }

    public long ClienteId { get; private set; }

    public long? UnidadeId { get; private set; }

    public void DefinirUnidade(long? unidadeId) => UnidadeId = unidadeId;
}

/// <summary>Um refresh token (só o hash). Os tokens de um login formam uma sessão.</summary>
public sealed class RefreshToken
{
    public RefreshToken(
        long usuarioId,
        Guid sessaoId,
        string tokenHash,
        string jti,
        long? clienteAtivoId,
        long? unidadeId,
        bool persistente,
        DateTime criadoEm,
        DateTime expiraEm)
    {
        UsuarioId = usuarioId;
        SessaoId = sessaoId;
        TokenHash = tokenHash;
        Jti = jti;
        ClienteAtivoId = clienteAtivoId;
        UnidadeId = unidadeId;
        Persistente = persistente;
        CriadoEm = criadoEm;
        ExpiraEm = expiraEm;
    }

    private RefreshToken()
    {
    }

    public long Id { get; private set; }

    public long UsuarioId { get; private set; }

    public Guid SessaoId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    /// <summary>Identificador do access token emitido junto com este refresh.</summary>
    public string Jti { get; private set; } = string.Empty;

    public long? ClienteAtivoId { get; private set; }

    public long? UnidadeId { get; private set; }

    public bool Persistente { get; private set; }

    public DateTime CriadoEm { get; private set; }

    public DateTime ExpiraEm { get; private set; }

    public DateTime? RevogadoEm { get; private set; }

    /// <summary>Hash do token que o substituiu; preenchido = já consumido.</summary>
    public string? SubstituidoPor { get; private set; }

    public bool Consumido => SubstituidoPor is not null;

    public bool ValidoEm(DateTime agora) => RevogadoEm is null && SubstituidoPor is null && ExpiraEm > agora;
}

public sealed class TentativaLogin
{
    public const int MaximoFalhas = 5;

    public static readonly TimeSpan Bloqueio = TimeSpan.FromMinutes(15);

    private TentativaLogin()
    {
    }

    public string Email { get; private set; } = string.Empty;

    public int Falhas { get; private set; }

    public DateTime? BloqueadoAte { get; private set; }

    public DateTime AtualizadoEm { get; private set; }
}

public sealed class PerfilCatalogo
{
    public PerfilCatalogo(Perfil codigo, string nome, NivelPerfil nivel, int ordem)
    {
        Codigo = codigo;
        Nome = nome;
        Nivel = nivel;
        Ordem = ordem;
    }

    private PerfilCatalogo()
    {
    }

    public Perfil Codigo { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public NivelPerfil Nivel { get; private set; }

    public int Ordem { get; private set; }

    public static IReadOnlyList<PerfilCatalogo> Todos { get; } =
    [
        new(Perfil.AdminGeral, "Administrador geral", NivelPerfil.Plataforma, (int)Perfil.AdminGeral),
        new(Perfil.AdminEmpresa, "Administrador da empresa", NivelPerfil.Empresa, (int)Perfil.AdminEmpresa),
        new(Perfil.AdminCliente, "Administrador do cliente", NivelPerfil.Cliente, (int)Perfil.AdminCliente),
        new(Perfil.Operador, "Operador", NivelPerfil.Cliente, (int)Perfil.Operador),
        new(Perfil.Leitor, "Leitor", NivelPerfil.Cliente, (int)Perfil.Leitor),
    ];
}

public sealed class AuditoriaEvento
{
    public AuditoriaEvento(
        string tipo,
        long? usuarioId,
        long? empresaId,
        long? clienteId,
        string? email,
        string? detalhe,
        DateTime criadoEm)
    {
        Tipo = tipo;
        UsuarioId = usuarioId;
        EmpresaId = empresaId;
        ClienteId = clienteId;
        Email = email;
        Detalhe = detalhe;
        CriadoEm = criadoEm;
    }

    private AuditoriaEvento()
    {
    }

    public long Id { get; private set; }

    public string Tipo { get; private set; } = string.Empty;

    public long? UsuarioId { get; private set; }

    public long? EmpresaId { get; private set; }

    public long? ClienteId { get; private set; }

    public string? Email { get; private set; }

    public string? Detalhe { get; private set; }

    public DateTime CriadoEm { get; private set; }
}
