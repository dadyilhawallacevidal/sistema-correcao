using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Identidade.Domain;

public sealed record UsuarioListado(Usuario Usuario, Guid? EmpresaPublicId, int QuantidadeVinculos);

public sealed record PaginaUsuarios(IReadOnlyList<UsuarioListado> Itens, int Total);

/// <param name="EmpresaId">Restringe à empresa.</param>
/// <param name="ClienteId">Restringe a quem tem vínculo com o cliente.</param>
/// <param name="PerfilMaximo">Restringe a perfis até este.</param>
public sealed record FiltroUsuarios(long? EmpresaId, long? ClienteId, Perfil? PerfilMaximo, Perfil? Perfil, bool? Ativo);

public interface IUsuarioRepositorio
{
    Task<Usuario?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Usuario?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<Usuario?> ObterPorEmailAsync(string email, CancellationToken ct);

    Task<bool> ExisteEmailAsync(string email, long? ignorarId, CancellationToken ct);

    Task<bool> ExisteAdminGeralAsync(CancellationToken ct);

    /// <param name="vinculosDoCliente">Quando informado, a contagem de vínculos considera só esse cliente.</param>
    Task<PaginaUsuarios> ListarAsync(Consulta consulta, FiltroUsuarios filtro, long? vinculosDoCliente, CancellationToken ct);

    void Adicionar(Usuario usuario);
}

public sealed record VinculoDetalhado(
    VinculoUsuarioCliente Vinculo,
    Guid ClientePublicId,
    string ClienteNome,
    string ClienteSlug,
    string? ClienteLogoHash,
    bool ClienteAtivo,
    Guid? UnidadePublicId,
    string? UnidadeNome);

public interface IVinculoRepositorio
{
    /// <summary>Todos os vínculos do usuário, ordenados pelo nome do cliente.</summary>
    Task<IReadOnlyList<VinculoDetalhado>> ListarAsync(long usuarioId, CancellationToken ct);

    Task<VinculoUsuarioCliente?> ObterAsync(long usuarioId, long clienteId, CancellationToken ct);

    void Adicionar(VinculoUsuarioCliente vinculo);

    void Remover(VinculoUsuarioCliente vinculo);

    Task RemoverTodosAsync(long usuarioId, CancellationToken ct);
}

/// <summary>Sessão à qual pertence um access token.</summary>
public sealed record SessaoAtual(Usuario Usuario, RefreshToken Token);

/// <summary>As revogações são gravadas imediatamente (participam da transação em curso).</summary>
public interface ISessaoRepositorio
{
    Task<RefreshToken?> ObterPorHashAsync(string tokenHash, CancellationToken ct);

    Task<SessaoAtual?> ObterPorJtiAsync(string jti, CancellationToken ct);

    /// <summary>Marca o token como usado de forma atômica; falso = já consumido ou revogado.</summary>
    Task<bool> ConsumirAsync(long id, string substituidoPor, CancellationToken ct);

    Task RevogarSessaoAsync(Guid sessaoId, DateTime agora, CancellationToken ct);

    Task RevogarDoUsuarioAsync(long usuarioId, DateTime agora, CancellationToken ct);

    /// <summary>Revoga as sessões do usuário que tinham este cliente como ativo.</summary>
    Task RevogarPorClienteAsync(long usuarioId, long clienteId, DateTime agora, CancellationToken ct);

    void Adicionar(RefreshToken token);
}

public interface ITentativaLoginRepositorio
{
    /// <summary>
    /// Conta a tentativa de forma atômica, antes de a senha ser conferida: em paralelo, só o limite passa.
    /// </summary>
    /// <returns>Nulo se a senha pode ser conferida; senão, o fim do bloqueio.</returns>
    Task<DateTime?> ReservarAsync(string email, DateTime agora, CancellationToken ct);

    Task LimparAsync(string email, CancellationToken ct);
}
