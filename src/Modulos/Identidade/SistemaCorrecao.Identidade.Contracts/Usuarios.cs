using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Identidade.Contracts;

public sealed record VinculoRequest(Guid? ClienteId, Guid? UnidadeId);

public sealed record CriarUsuarioRequest(
    Guid? EmpresaId,
    string? Nome,
    string? Email,
    string? Perfil,
    bool? Ativo,
    IReadOnlyList<VinculoRequest>? Vinculos);

public sealed record AtualizarUsuarioRequest(string? Nome, string? Email, string? Perfil, bool? Ativo, Guid? EmpresaId);

public sealed record DefinirVinculoRequest(Guid? UnidadeId);

public sealed class FiltroUsuariosRequest : ParametrosListagem
{
    public string? Perfil { get; set; }

    public bool? Ativo { get; set; }

    public Guid? ClienteId { get; set; }

    public Guid? EmpresaId { get; set; }
}

public sealed record VinculoResponse(
    Guid Id,
    Guid ClienteId,
    string ClienteNome,
    Guid? UnidadeId,
    string? UnidadeNome,
    DateTime CriadoEm);

public sealed record UsuarioItemResponse(
    Guid Id,
    Guid? EmpresaId,
    string Nome,
    string Email,
    string Perfil,
    bool Ativo,
    bool TrocaSenhaObrigatoria,
    DateTime? UltimoAcessoEm,
    int QuantidadeVinculos,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public record UsuarioResponse(
    Guid Id,
    Guid? EmpresaId,
    string Nome,
    string Email,
    string Perfil,
    bool Ativo,
    bool TrocaSenhaObrigatoria,
    DateTime? UltimoAcessoEm,
    IReadOnlyList<VinculoResponse> Vinculos,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public sealed record UsuarioCriadoResponse(
    Guid Id,
    Guid? EmpresaId,
    string Nome,
    string Email,
    string Perfil,
    bool Ativo,
    bool TrocaSenhaObrigatoria,
    DateTime? UltimoAcessoEm,
    IReadOnlyList<VinculoResponse> Vinculos,
    DateTime CriadoEm,
    DateTime AtualizadoEm,
    string SenhaTemporaria)
    : UsuarioResponse(Id, EmpresaId, Nome, Email, Perfil, Ativo, TrocaSenhaObrigatoria, UltimoAcessoEm, Vinculos, CriadoEm, AtualizadoEm);

public sealed record SenhaTemporariaResponse(Guid UsuarioId, string SenhaTemporaria);

public sealed record PerfilResponse(string Codigo, string Nome, string Nivel, int Ordem);

public interface IUsuarioService
{
    Task<ResultadoPaginado<UsuarioItemResponse>> ListarAsync(FiltroUsuariosRequest filtro, CancellationToken ct);

    Task<UsuarioResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<UsuarioCriadoResponse> CriarAsync(CriarUsuarioRequest request, CancellationToken ct);

    Task<UsuarioResponse> AtualizarAsync(Guid id, AtualizarUsuarioRequest request, CancellationToken ct);

    Task DesativarAsync(Guid id, CancellationToken ct);

    Task<SenhaTemporariaResponse> RedefinirSenhaAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<VinculoResponse>> ListarVinculosAsync(Guid id, CancellationToken ct);

    Task<(VinculoResponse Vinculo, bool Criado)> DefinirVinculoAsync(Guid id, Guid clienteId, DefinirVinculoRequest request, CancellationToken ct);

    Task RemoverVinculoAsync(Guid id, Guid clienteId, CancellationToken ct);

    IReadOnlyList<PerfilResponse> ListarPerfis();
}

public sealed record AdministradorCriado(Guid Id, string Email, string SenhaTemporaria);

/// <summary>Usado pelo módulo Tenancy ao criar uma empresa.</summary>
public interface ICriadorDeAdministradorEmpresa
{
    /// <summary>Acrescenta o usuário à unidade de trabalho; quem chama salva. Recusa e-mail repetido.</summary>
    Task<AdministradorCriado> CriarAsync(long empresaId, string nome, string email, CancellationToken ct);
}
