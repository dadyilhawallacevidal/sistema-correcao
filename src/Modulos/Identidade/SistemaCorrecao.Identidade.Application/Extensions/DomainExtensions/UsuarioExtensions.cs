using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;

namespace SistemaCorrecao.Identidade.Application.Extensions.DomainExtensions;

public static class UsuarioExtensions
{
    public static UsuarioItemResponse ToItemResponse(this UsuarioListado item) => new(
        item.Usuario.PublicId,
        item.EmpresaPublicId,
        item.Usuario.Nome,
        item.Usuario.Email,
        item.Usuario.Perfil.ToString(),
        item.Usuario.Ativo,
        item.Usuario.TrocaSenhaObrigatoria,
        item.Usuario.UltimoAcessoEm,
        item.QuantidadeVinculos,
        item.Usuario.CriadoEm,
        item.Usuario.AtualizadoEm);

    public static UsuarioResponse ToResponse(this Usuario usuario, Guid? empresaId, IReadOnlyList<VinculoResponse> vinculos) => new(
        usuario.PublicId,
        empresaId,
        usuario.Nome,
        usuario.Email,
        usuario.Perfil.ToString(),
        usuario.Ativo,
        usuario.TrocaSenhaObrigatoria,
        usuario.UltimoAcessoEm,
        vinculos,
        usuario.CriadoEm,
        usuario.AtualizadoEm);

    public static UsuarioCriadoResponse ToCriadoResponse(this UsuarioResponse r, string senhaTemporaria) => new(
        r.Id, r.EmpresaId, r.Nome, r.Email, r.Perfil, r.Ativo, r.TrocaSenhaObrigatoria, r.UltimoAcessoEm,
        r.Vinculos, r.CriadoEm, r.AtualizadoEm, senhaTemporaria);

    public static VinculoResponse ToResponse(this VinculoDetalhado d) => new(
        d.Vinculo.PublicId,
        d.ClientePublicId,
        d.ClienteNome,
        d.UnidadePublicId,
        d.UnidadeNome,
        d.Vinculo.CriadoEm);

    public static PerfilResponse ToResponse(this PerfilCatalogo perfil)
        => new(perfil.Codigo.ToString(), perfil.Nome, perfil.Nivel.ToString(), perfil.Ordem);
}
