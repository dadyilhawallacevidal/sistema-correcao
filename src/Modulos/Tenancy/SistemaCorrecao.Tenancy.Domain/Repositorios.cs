using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Tenancy.Domain;

public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Total);

public sealed record EmpresaComTotal(Empresa Empresa, int QuantidadeClientes);

public interface IEmpresaRepositorio
{
    Task<Empresa?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Empresa?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<Empresa?> ObterPorDominioAsync(string dominio, CancellationToken ct);

    Task<bool> ExisteNomeAsync(string nome, long? ignorarId, CancellationToken ct);

    Task<bool> ExisteSlugAsync(string slug, CancellationToken ct);

    /// <summary>O domínio é único entre empresas e clientes.</summary>
    Task<bool> DominioEmUsoAsync(string dominio, long? ignorarEmpresaId, long? ignorarClienteId, CancellationToken ct);

    Task<Pagina<EmpresaComTotal>> ListarAsync(Consulta consulta, bool? ativo, long? somenteId, CancellationToken ct);

    Task<int> ContarClientesAsync(long empresaId, CancellationToken ct);

    void Adicionar(Empresa empresa);
}

public interface IClienteRepositorio
{
    Task<Cliente?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Cliente?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<Cliente?> ObterPorDominioAsync(string dominio, CancellationToken ct);

    Task<bool> ExisteNomeAsync(long empresaId, string nome, long? ignorarId, CancellationToken ct);

    Task<bool> ExisteSlugAsync(long empresaId, string slug, CancellationToken ct);

    Task<Pagina<Cliente>> ListarAsync(Consulta consulta, bool? ativo, long? empresaId, CancellationToken ct);

    /// <summary>Clientes ativos de empresas ativas, ordenados por nome.</summary>
    Task<IReadOnlyList<Cliente>> ListarAtivosAsync(long? empresaId, CancellationToken ct);

    void Adicionar(Cliente cliente);
}

/// <summary>
/// Os métodos sem <c>clienteId</c> enxergam apenas o tenant do token (filtro global).
/// Os com <c>clienteId</c> ignoram o filtro e exigem o cliente explicitamente.
/// </summary>
public interface IUnidadeRepositorio
{
    Task<Unidade?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Pagina<Unidade>> ListarAsync(Consulta consulta, bool? ativo, string? distrito, long? somenteId, CancellationToken ct);

    Task<IReadOnlyList<string>> ListarDistritosAsync(long? somenteId, CancellationToken ct);

    Task<bool> ExisteNomeAsync(string nome, long? ignorarId, CancellationToken ct);

    Task<bool> ExisteInepAsync(string codigoInep, long? ignorarId, CancellationToken ct);

    Task<Unidade?> ObterDoClienteAsync(long clienteId, Guid publicId, CancellationToken ct);

    Task<Unidade?> ObterPorIdDoClienteAsync(long clienteId, long id, CancellationToken ct);

    /// <summary>Empresa dona da unidade, para distinguir "unidade de outro cliente" de "inexistente".</summary>
    Task<long?> ObterEmpresaDaUnidadeAsync(Guid publicId, CancellationToken ct);

    void Adicionar(Unidade unidade);
}
