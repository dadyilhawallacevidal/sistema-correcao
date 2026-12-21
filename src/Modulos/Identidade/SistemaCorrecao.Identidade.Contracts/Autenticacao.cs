using System.Text.Json.Serialization;
using SistemaCorrecao.Compartilhado.Contratos;

namespace SistemaCorrecao.Identidade.Contracts;

public sealed record LoginRequest(
    string? Email,
    [property: JsonConverter(typeof(ConversorSemTrim))] string? Senha,
    string? Dominio,
    bool ManterConectado);

public sealed record RefreshRequest(string? RefreshToken);

public sealed record LogoutRequest(string? RefreshToken);

public sealed record TrocarClienteRequest(Guid? ClienteId);

public sealed record TrocarSenhaRequest(
    [property: JsonConverter(typeof(ConversorSemTrim))] string? SenhaAtual,
    [property: JsonConverter(typeof(ConversorSemTrim))] string? NovaSenha);

public sealed record UsuarioSessao(Guid Id, string Nome, string Perfil);

public sealed record AuthResponse(
    string AccessToken,
    string TokenType,
    DateTime ExpiraEm,
    string RefreshToken,
    DateTime RefreshExpiraEm,
    bool TrocaSenhaObrigatoria,
    bool RequerSelecaoCliente,
    UsuarioSessao Usuario,
    Referencia? ClienteAtivo);

public sealed record EuUsuario(Guid Id, string Nome, string Email, string Perfil, bool TrocaSenhaObrigatoria);

public sealed record ClienteDisponivel(Guid Id, string Nome, string Slug, string? LogoUrl, Guid? UnidadeId);

public sealed record EuResponse(
    EuUsuario Usuario,
    MarcaResumo? Empresa,
    MarcaResumo? ClienteAtivo,
    Referencia? UnidadeAtiva,
    TemaResponse Tema,
    IReadOnlyList<ClienteDisponivel> ClientesDisponiveis);

public interface IAutenticacaoService
{
    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct);

    Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct);

    Task LogoutAsync(LogoutRequest? request, CancellationToken ct);

    Task<AuthResponse> TrocarClienteAsync(TrocarClienteRequest request, CancellationToken ct);

    Task<EuResponse> ObterEuAsync(CancellationToken ct);

    Task<AuthResponse> TrocarSenhaAsync(TrocarSenhaRequest request, CancellationToken ct);
}
