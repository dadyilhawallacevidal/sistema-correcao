using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Tenancy.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Tenancy.Application.Factories;
using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Services;

/// <summary>Dado de cliente: tudo vale só para o tenant do token e, se houver, para a unidade dele.</summary>
public sealed class UnidadeService(
    IUnidadeRepositorio unidades,
    IRegistroAuditoria auditoria,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    ISequenciaTenant sequencias,
    IContextoAtual contexto) : IUnidadeService
{
    private long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    public async Task<ResultadoPaginado<UnidadeResponse>> ListarAsync(FiltroUnidadesRequest filtro, CancellationToken ct)
    {
        _ = Tenant;
        var pagina = await unidades.ListarAsync(
            ConsultaHelper.Interpretar(filtro), filtro.Ativo, TextoHelper.Opcional(filtro.Distrito), contexto.UnidadeId, ct);

        return new ResultadoPaginado<UnidadeResponse>(
            [.. pagina.Itens.Select(u => u.ToResponse())], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<UnidadeResponse> ObterAsync(Guid id, CancellationToken ct)
        => (await ObterVisivelAsync(id, ct)).ToResponse();

    public async Task<UnidadeResponse> CriarAsync(SalvarUnidadeRequest request, CancellationToken ct)
    {
        var tenant = Tenant;
        ExigirEscrita();
        var unidade = UnidadeFactory.Create(tenant, request);
        await ExigirUnicidadeAsync(unidade.Nome, unidade.CodigoInep, null, ct);

        unidade.AtribuirCodigo(await sequencias.ProximoAsync(Sequencias.Unidade, ct));
        unidades.Adicionar(unidade);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Criacao, tenant, ct);

        return unidade.ToResponse();
    }

    public async Task<UnidadeResponse> AtualizarAsync(Guid id, SalvarUnidadeRequest request, CancellationToken ct)
    {
        var unidade = await ObterVisivelAsync(id, ct);
        ExigirEscrita();
        await ExigirUnicidadeAsync(request.Nome!.Trim(), TextoHelper.Opcional(request.CodigoInep), unidade.Id, ct);

        var estavaAtivo = unidade.Ativo;
        unidade.Atualizar(request.Nome, request.CodigoInep, request.Distrito);
        if (request.Ativo is true)
        {
            unidade.Ativar();
        }
        else if (request.Ativo is false)
        {
            unidade.Desativar();
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        if (unidade.Ativo != estavaAtivo)
        {
            await AuditarAsync(unidade.Ativo ? TiposAuditoria.Reativacao : TiposAuditoria.Desativacao, Tenant, ct);
        }

        return unidade.ToResponse();
    }

    public async Task DesativarAsync(Guid id, CancellationToken ct)
    {
        var unidade = await ObterVisivelAsync(id, ct);
        ExigirEscrita();
        if (!unidade.Ativo)
        {
            return;
        }

        unidade.Desativar();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Desativacao, Tenant, ct);
    }

    public async Task<IReadOnlyList<string>> ListarDistritosAsync(CancellationToken ct)
    {
        _ = Tenant;
        return await unidades.ListarDistritosAsync(contexto.UnidadeId, ct);
    }

    private void ExigirEscrita()
    {
        if (contexto.UnidadeId is not null)
        {
            throw Erro.AcessoNegado("Seu acesso é restrito a uma unidade.");
        }
    }

    private async Task<Unidade> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        var unidade = await unidades.ObterAsync(id, ct);
        return unidade is not null && (contexto.UnidadeId is null || unidade.Id == contexto.UnidadeId)
            ? unidade
            : throw Erro.NaoEncontrado();
    }

    private async Task ExigirUnicidadeAsync(string nome, string? inep, long? ignorarId, CancellationToken ct)
    {
        if (await unidades.ExisteNomeAsync(nome, ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe uma unidade com este nome.");
        }

        if (inep is not null && await unidades.ExisteInepAsync(inep, ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe uma unidade com este código INEP.");
        }
    }

    private Task AuditarAsync(string tipo, long tenant, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, tenant, Detalhe: "unidade"), ct);
}
