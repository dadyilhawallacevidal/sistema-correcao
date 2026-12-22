using SistemaCorrecao.Compartilhado.Contratos;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Tenancy.Contracts;

public sealed record TemaRequest(string? CorPrimaria, string? CorSecundaria);

public sealed record AdministradorRequest(string? Nome, string? Email);

public sealed record CriarEmpresaRequest(
    string? Nome,
    string? Slug,
    string? Dominio,
    string? EmailRemetente,
    TemaRequest? Tema,
    bool? Ativo,
    AdministradorRequest? Administrador);

public sealed record AtualizarEmpresaRequest(
    string? Nome,
    string? Slug,
    string? Dominio,
    string? EmailRemetente,
    TemaRequest? Tema,
    bool? Ativo);

public sealed class FiltroEmpresasRequest : ParametrosListagem
{
    public bool? Ativo { get; set; }
}

public record EmpresaResponse(
    Guid Id,
    string Nome,
    string Slug,
    string? Dominio,
    string? EmailRemetente,
    TemaResponse Tema,
    string? LogoUrl,
    bool Ativo,
    int QuantidadeClientes,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public sealed record AdministradorResponse(Guid Id, string Email, string SenhaTemporaria);

public sealed record EmpresaCriadaResponse(
    Guid Id,
    string Nome,
    string Slug,
    string? Dominio,
    string? EmailRemetente,
    TemaResponse Tema,
    string? LogoUrl,
    bool Ativo,
    int QuantidadeClientes,
    DateTime CriadoEm,
    DateTime AtualizadoEm,
    AdministradorResponse Administrador)
    : EmpresaResponse(Id, Nome, Slug, Dominio, EmailRemetente, Tema, LogoUrl, Ativo, QuantidadeClientes, CriadoEm, AtualizadoEm);

public sealed record CriarClienteRequest(
    Guid? EmpresaId,
    string? Nome,
    string? Slug,
    string? Dominio,
    TemaRequest? Tema,
    bool? Ativo);

public sealed record AtualizarClienteRequest(
    Guid? EmpresaId,
    string? Nome,
    string? Slug,
    string? Dominio,
    TemaRequest? Tema,
    bool? Ativo);

public sealed class FiltroClientesRequest : ParametrosListagem
{
    public bool? Ativo { get; set; }

    public Guid? EmpresaId { get; set; }
}

public sealed record ClienteResponse(
    Guid Id,
    Guid EmpresaId,
    string Nome,
    string Slug,
    string? Dominio,
    TemaResponse Tema,
    TemaResponse TemaEfetivo,
    string? LogoUrl,
    bool Ativo,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public sealed record SalvarUnidadeRequest(string? Nome, string? CodigoInep, string? Distrito, bool? Ativo);

public sealed class FiltroUnidadesRequest : ParametrosListagem
{
    public string? Distrito { get; set; }

    public bool? Ativo { get; set; }
}

public sealed record UnidadeResponse(
    Guid Id,
    int Codigo,
    string Nome,
    string? CodigoInep,
    string? Distrito,
    bool Ativo,
    DateTime CriadoEm,
    DateTime AtualizadoEm);

public sealed record LogoResponse(string LogoUrl);

public sealed record LogoArquivo(byte[] Conteudo, string TipoConteudo, string Hash);

public sealed record IdentidadePublicaResponse(MarcaResumo Empresa, MarcaResumo? Cliente, TemaResponse Tema);

public interface IEmpresaService
{
    Task<ResultadoPaginado<EmpresaResponse>> ListarAsync(FiltroEmpresasRequest filtro, CancellationToken ct);

    Task<EmpresaResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<EmpresaCriadaResponse> CriarAsync(CriarEmpresaRequest request, CancellationToken ct);

    Task<EmpresaResponse> AtualizarAsync(Guid id, AtualizarEmpresaRequest request, CancellationToken ct);

    Task DesativarAsync(Guid id, CancellationToken ct);
}

public interface IClienteService
{
    Task<ResultadoPaginado<ClienteResponse>> ListarAsync(FiltroClientesRequest filtro, CancellationToken ct);

    Task<ClienteResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<ClienteResponse> CriarAsync(CriarClienteRequest request, CancellationToken ct);

    Task<ClienteResponse> AtualizarAsync(Guid id, AtualizarClienteRequest request, CancellationToken ct);

    Task DesativarAsync(Guid id, CancellationToken ct);
}

public interface IUnidadeService
{
    Task<ResultadoPaginado<UnidadeResponse>> ListarAsync(FiltroUnidadesRequest filtro, CancellationToken ct);

    Task<UnidadeResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<UnidadeResponse> CriarAsync(SalvarUnidadeRequest request, CancellationToken ct);

    Task<UnidadeResponse> AtualizarAsync(Guid id, SalvarUnidadeRequest request, CancellationToken ct);

    Task DesativarAsync(Guid id, CancellationToken ct);

    Task<IReadOnlyList<string>> ListarDistritosAsync(CancellationToken ct);
}

public enum DonoDaLogo
{
    Empresa,
    Cliente,
}

public interface ILogoService
{
    Task<LogoResponse> EnviarAsync(DonoDaLogo dono, Guid id, ReadOnlyMemory<byte> conteudo, string? tipoDeclarado, CancellationToken ct);

    Task RemoverAsync(DonoDaLogo dono, Guid id, CancellationToken ct);

    Task<LogoArquivo> ObterAsync(DonoDaLogo dono, Guid id, CancellationToken ct);
}

public interface IIdentidadePublicaService
{
    Task<IdentidadePublicaResponse> ObterAsync(string? dominio, CancellationToken ct);
}
