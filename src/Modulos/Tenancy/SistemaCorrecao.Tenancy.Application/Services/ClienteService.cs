using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Tenancy.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Tenancy.Application.Factories;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Services;

public sealed class ClienteService(
    IClienteRepositorio clientes,
    IEmpresaRepositorio empresas,
    IRegistroAuditoria auditoria,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual contexto) : IClienteService
{
    private Perfil Perfil => contexto.Usuario.Perfil;

    public async Task<ResultadoPaginado<ClienteResponse>> ListarAsync(FiltroClientesRequest filtro, CancellationToken ct)
    {
        long? empresaId = Perfil == Perfil.AdminGeral ? null : contexto.Usuario.EmpresaId;

        if (filtro.EmpresaId is { } publicId)
        {
            var empresa = await empresas.ObterAsync(publicId, ct);
            if (empresa is null || (empresaId is not null && empresa.Id != empresaId))
            {
                return new ResultadoPaginado<ClienteResponse>([], 0, filtro.Pagina, filtro.Tamanho);
            }

            empresaId = empresa.Id;
        }

        var pagina = await clientes.ListarAsync(ConsultaHelper.Interpretar(filtro), filtro.Ativo, empresaId, ct);

        return new ResultadoPaginado<ClienteResponse>(
            [.. pagina.Itens.Select(c => c.ToResponse(c.Empresa!))], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<ClienteResponse> ObterAsync(Guid id, CancellationToken ct)
    {
        var cliente = await ObterVisivelAsync(id, ct);
        return cliente.ToResponse(cliente.Empresa!);
    }

    public async Task<ClienteResponse> CriarAsync(CriarClienteRequest request, CancellationToken ct)
    {
        var empresa = await ResolverEmpresaAsync(request.EmpresaId, ct);
        var cliente = ClienteFactory.Create(empresa.Id, request);

        await ExigirNomeLivreAsync(empresa.Id, cliente.Nome, null, ct);
        if (await clientes.ExisteSlugAsync(empresa.Id, cliente.Slug, ct))
        {
            throw Erro.Duplicado("Já existe um cliente com este slug na empresa.");
        }

        await ExigirDominioLivreAsync(cliente.Dominio, null, ct);

        clientes.Adicionar(cliente);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Criacao, cliente, ct);

        return cliente.ToResponse(empresa);
    }

    public async Task<ClienteResponse> AtualizarAsync(Guid id, AtualizarClienteRequest request, CancellationToken ct)
    {
        var cliente = await ObterVisivelAsync(id, ct);
        var empresa = cliente.Empresa!;

        if (request.EmpresaId is { } informada && informada != empresa.PublicId)
        {
            throw Erro.Validacao("empresaId", "A empresa do cliente não pode ser alterada.");
        }

        if (TextoHelper.Opcional(request.Slug) is { } slug && slug != cliente.Slug)
        {
            throw Erro.Validacao("slug", "O slug não pode ser alterado.");
        }

        var dominio = TextoHelper.OpcionalMinusculo(request.Dominio);
        await ExigirNomeLivreAsync(empresa.Id, request.Nome!.Trim(), cliente.Id, ct);
        await ExigirDominioLivreAsync(dominio, cliente.Id, ct);

        var estavaAtivo = cliente.Ativo;
        cliente.Atualizar(request.Nome, dominio, TemaFactory.Create(request.Tema));
        if (request.Ativo is true)
        {
            cliente.Ativar();
        }
        else if (request.Ativo is false)
        {
            cliente.Desativar();
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        if (cliente.Ativo != estavaAtivo)
        {
            await AuditarAsync(cliente.Ativo ? TiposAuditoria.Reativacao : TiposAuditoria.Desativacao, cliente, ct);
        }

        return cliente.ToResponse(empresa);
    }

    public async Task DesativarAsync(Guid id, CancellationToken ct)
    {
        var cliente = await ObterVisivelAsync(id, ct);
        if (!cliente.Ativo)
        {
            return;
        }

        cliente.Desativar();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Desativacao, cliente, ct);
    }

    private async Task<Cliente> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        if (Perfil < Perfil.AdminEmpresa && contexto.TenantId is null)
        {
            throw Erro.ClienteAtivoObrigatorio();
        }

        var cliente = await clientes.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();
        var visivel = Perfil switch
        {
            Perfil.AdminGeral => true,
            Perfil.AdminEmpresa => cliente.EmpresaId == contexto.Usuario.EmpresaId,
            _ => cliente.Id == contexto.TenantId,
        };

        return visivel ? cliente : throw Erro.NaoEncontrado();
    }

    private async Task<Empresa> ResolverEmpresaAsync(Guid? informada, CancellationToken ct)
    {
        if (Perfil == Perfil.AdminGeral)
        {
            return informada is { } id
                ? await empresas.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado()
                : throw Erro.Validacao("empresaId", "Informe a empresa do cliente.");
        }

        var propria = contexto.Usuario.EmpresaId is { } empresaId ? await empresas.ObterPorIdAsync(empresaId, ct) : null;
        return propria is not null && (informada is null || informada == propria.PublicId)
            ? propria
            : throw Erro.AcessoNegado("Você só cria clientes na própria empresa.");
    }

    private async Task ExigirNomeLivreAsync(long empresaId, string nome, long? ignorarId, CancellationToken ct)
    {
        if (await clientes.ExisteNomeAsync(empresaId, nome, ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe um cliente com este nome na empresa.");
        }
    }

    private async Task ExigirDominioLivreAsync(string? dominio, long? ignorarId, CancellationToken ct)
    {
        if (dominio is not null && await empresas.DominioEmUsoAsync(dominio, null, ignorarId, ct))
        {
            throw Erro.Duplicado("Este domínio já está em uso.");
        }
    }

    private Task AuditarAsync(string tipo, Cliente cliente, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(tipo, contexto.Usuario.Id, cliente.EmpresaId, cliente.Id, Detalhe: "cliente"), ct);
}
