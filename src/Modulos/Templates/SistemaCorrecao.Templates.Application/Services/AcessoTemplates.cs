using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>O que os serviços do módulo têm em comum: tenant, escopo de unidade, 404 e auditoria.</summary>
public sealed class AcessoTemplates(
    ITemplateRepositorio templates,
    IVersaoLayoutRepositorio layouts,
    IClienteDoContexto clientes,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto)
{
    public long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    public long UsuarioId => contexto.Usuario.Id;

    public Perfil Perfil => contexto.Usuario.Perfil;

    /// <summary>Quem está restrito a uma unidade não escreve em templates.</summary>
    public void ExigirEscrita()
    {
        _ = Tenant;
        if (contexto.UnidadeId is not null)
        {
            throw Erro.AcessoNegado("Seu acesso é restrito a uma unidade.");
        }
    }

    /// <summary>404 também para template de outro cliente (filtro global).</summary>
    public async Task<Template> ObterAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        return await templates.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();
    }

    public async Task<VersaoLayout> ObterLayoutAsync(Template template, int versao, CancellationToken ct)
        => await layouts.ObterAsync(template.Id, versao, ct) ?? throw Erro.NaoEncontrado();

    public async Task<Guid> ClienteAsync(CancellationToken ct) => (await clientes.ObterAsync(ct)).PublicId;

    public Task AuditarAsync(string tipo, string detalhe, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, Tenant, Detalhe: detalhe), ct);
}
