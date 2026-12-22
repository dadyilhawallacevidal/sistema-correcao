using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Tenancy.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Tenancy.Application.Factories;
using SistemaCorrecao.Tenancy.Application.Validators;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Services;

public sealed class EmpresaService(
    IEmpresaRepositorio empresas,
    ICriadorDeAdministradorEmpresa administradores,
    IRegistroAuditoria auditoria,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual contexto) : IEmpresaService
{
    private bool Plataforma => contexto.Usuario.Perfil == Perfil.AdminGeral;

    public async Task<ResultadoPaginado<EmpresaResponse>> ListarAsync(FiltroEmpresasRequest filtro, CancellationToken ct)
    {
        var somente = Plataforma ? null : contexto.Usuario.EmpresaId;
        var pagina = await empresas.ListarAsync(ConsultaHelper.Interpretar(filtro), filtro.Ativo, somente, ct);

        return new ResultadoPaginado<EmpresaResponse>(
            [.. pagina.Itens.Select(i => i.Empresa.ToResponse(i.QuantidadeClientes))], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<EmpresaResponse> ObterAsync(Guid id, CancellationToken ct)
        => await DetalharAsync(await ObterVisivelAsync(id, ct), ct);

    public async Task<EmpresaCriadaResponse> CriarAsync(CriarEmpresaRequest request, CancellationToken ct)
    {
        var empresa = EmpresaFactory.Create(request);

        await ExigirNomeLivreAsync(empresa.Nome, null, ct);
        if (await empresas.ExisteSlugAsync(empresa.Slug, ct))
        {
            throw Erro.Duplicado("Já existe uma empresa com este slug.");
        }

        await ExigirDominioLivreAsync(empresa.Dominio, null, ct);

        AdministradorCriado? administrador = null;
        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                empresas.Adicionar(empresa);
                await unidadeDeTrabalho.SalvarAsync(ct);
                administrador = await administradores.CriarAsync(
                    empresa.Id, request.Administrador!.Nome!, request.Administrador.Email!, ct);
                await unidadeDeTrabalho.SalvarAsync(ct);
                return true;
            },
            ct);

        await AuditarAsync(TiposAuditoria.Criacao, empresa, ct);

        return empresa.ToResponse(0).ToCriadaResponse(
            new AdministradorResponse(administrador!.Id, administrador.Email, administrador.SenhaTemporaria));
    }

    public async Task<EmpresaResponse> AtualizarAsync(Guid id, AtualizarEmpresaRequest request, CancellationToken ct)
    {
        var empresa = await ObterVisivelAsync(id, ct);

        if (TextoHelper.Opcional(request.Slug) is { } slug && slug != empresa.Slug)
        {
            throw Erro.Validacao("slug", "O slug não pode ser alterado.");
        }

        if (request.Ativo is { } ativo && ativo != empresa.Ativo && !Plataforma)
        {
            throw Erro.AcessoNegado("Somente o administrador da plataforma ativa ou desativa empresas.");
        }

        var dominio = TextoHelper.OpcionalMinusculo(request.Dominio);
        await ExigirNomeLivreAsync(request.Nome!.Trim(), empresa.Id, ct);
        await ExigirDominioLivreAsync(dominio, empresa.Id, ct);

        var estavaAtivo = empresa.Ativo;
        empresa.Atualizar(request.Nome, dominio, request.EmailRemetente, TemaFactory.Create(request.Tema));
        if (request.Ativo is true)
        {
            empresa.Ativar();
        }
        else if (request.Ativo is false)
        {
            empresa.Desativar();
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        if (empresa.Ativo != estavaAtivo)
        {
            await AuditarAsync(empresa.Ativo ? TiposAuditoria.Reativacao : TiposAuditoria.Desativacao, empresa, ct);
        }

        return await DetalharAsync(empresa, ct);
    }

    public async Task DesativarAsync(Guid id, CancellationToken ct)
    {
        var empresa = await ObterVisivelAsync(id, ct);
        if (!empresa.Ativo)
        {
            return;
        }

        empresa.Desativar();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Desativacao, empresa, ct);
    }

    private async Task<Empresa> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        var empresa = await empresas.ObterAsync(id, ct);
        return empresa is not null && (Plataforma || empresa.Id == contexto.Usuario.EmpresaId)
            ? empresa
            : throw Erro.NaoEncontrado();
    }

    private async Task<EmpresaResponse> DetalharAsync(Empresa empresa, CancellationToken ct)
        => empresa.ToResponse(await empresas.ContarClientesAsync(empresa.Id, ct));

    private async Task ExigirNomeLivreAsync(string nome, long? ignorarId, CancellationToken ct)
    {
        if (await empresas.ExisteNomeAsync(nome, ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe uma empresa com este nome.");
        }
    }

    private async Task ExigirDominioLivreAsync(string? dominio, long? ignorarId, CancellationToken ct)
    {
        if (dominio is not null && await empresas.DominioEmUsoAsync(dominio, ignorarId, null, ct))
        {
            throw Erro.Duplicado("Este domínio já está em uso.");
        }
    }

    private Task AuditarAsync(string tipo, Empresa empresa, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(tipo, contexto.Usuario.Id, empresa.Id, Detalhe: "empresa"), ct);
}
