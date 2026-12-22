using SistemaCorrecao.Compartilhado.Contratos;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Extensions.DomainExtensions;

public static class TenancyExtensions
{
    public static TemaResponse ToResponse(this Tema tema) => new(tema.CorPrimaria, tema.CorSecundaria);

    /// <summary>A empresa devolve o tema já resolvido: ausente = padrão da plataforma.</summary>
    public static EmpresaResponse ToResponse(this Empresa e, int quantidadeClientes) => new(
        e.PublicId,
        e.Nome,
        e.Slug,
        e.Dominio,
        e.EmailRemetente,
        Tema.Efetivo(null, e.Tema).ToResponse(),
        UrlLogo.Empresa(e.PublicId, e.LogoHash),
        e.Ativo,
        quantidadeClientes,
        e.CriadoEm,
        e.AtualizadoEm);

    public static EmpresaCriadaResponse ToCriadaResponse(this EmpresaResponse r, AdministradorResponse administrador) => new(
        r.Id, r.Nome, r.Slug, r.Dominio, r.EmailRemetente, r.Tema, r.LogoUrl, r.Ativo, r.QuantidadeClientes,
        r.CriadoEm, r.AtualizadoEm, administrador);

    public static ClienteResponse ToResponse(this Cliente c, Empresa empresa) => new(
        c.PublicId,
        empresa.PublicId,
        c.Nome,
        c.Slug,
        c.Dominio,
        c.Tema.ToResponse(),
        Tema.Efetivo(c.Tema, empresa.Tema).ToResponse(),
        UrlLogo.Cliente(c.PublicId, c.LogoHash),
        c.Ativo,
        c.CriadoEm,
        c.AtualizadoEm);

    public static UnidadeResponse ToResponse(this Unidade u)
        => new(u.PublicId, u.Codigo, u.Nome, u.CodigoInep, u.Distrito, u.Ativo, u.CriadoEm, u.AtualizadoEm);
}
