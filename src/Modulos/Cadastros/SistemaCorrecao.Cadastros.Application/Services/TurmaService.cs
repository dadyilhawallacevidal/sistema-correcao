using SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Cadastros.Application.Factories;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Cadastros.Application.Services;

/// <summary>Quem é restrito a uma unidade só alcança as turmas dela.</summary>
public sealed class TurmaService(
    ITurmaRepositorio turmas,
    IUnidadeRepositorio unidades,
    ISequenciaTenant sequencias,
    IUnidadeDeTrabalho trabalho,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : ITurmaService
{
    private long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    public async Task<ResultadoPaginado<TurmaResponse>> ListarAsync(FiltroTurmasRequest filtro, CancellationToken ct)
    {
        _ = Tenant;
        var pagina = await turmas.ListarAsync(
            ConsultaHelper.Interpretar(filtro),
            new FiltroDeTurmas(
                contexto.UnidadeId, filtro.UnidadeId, filtro.AnoLetivo, TextoHelper.Opcional(filtro.Serie),
                filtro.Turno, filtro.Ativo),
            ct);

        return new ResultadoPaginado<TurmaResponse>(
            [.. pagina.Itens.Select(t => t.ToResponse())], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<TurmaResponse> ObterAsync(Guid id, CancellationToken ct)
        => (await ObterVisivelAsync(id, ct)).ToResponse();

    public async Task<TurmaResponse> CriarAsync(SalvarTurmaRequest request, CancellationToken ct)
    {
        var tenant = Tenant;
        var unidade = await unidades.ObterAsync(request.UnidadeId!.Value, ct);
        if (contexto.UnidadeId is { } escopo && unidade?.Id != escopo)
        {
            throw Erro.NaoEncontrado();
        }

        if (unidade is not { Ativo: true })
        {
            throw Erro.Validacao("unidadeId", "Informe uma unidade ativa do cliente.");
        }

        await ExigirUnicidadeAsync(unidade.Id, request, null, ct);
        var turma = TurmaFactory.Create(
            tenant, await sequencias.ProximoAsync(Sequencias.Turma, ct), unidade.Id, request);
        turmas.Adicionar(turma);
        await trabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Criacao, turma, ct);

        return turma.ToResponse(unidade.PublicId, unidade.Nome, 0);
    }

    public async Task<TurmaResponse> AtualizarAsync(Guid id, SalvarTurmaRequest request, CancellationToken ct)
    {
        var detalhe = await ObterVisivelAsync(id, ct);
        var turma = await turmas.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();
        if (request.UnidadeId != detalhe.UnidadePublicId)
        {
            throw Erro.Validacao("unidadeId", "A unidade da turma não pode ser alterada.");
        }

        await ExigirUnicidadeAsync(turma.UnidadeId, request, turma.Id, ct);
        var estavaAtiva = turma.Ativo;
        if (request.Ativo == false && turma.Ativo)
        {
            turma.Desativar(await turmas.TemAlunoAtivoAsync(turma.Id, ct));
        }
        else if (request.Ativo == true)
        {
            turma.Ativar();
        }

        turma.Atualizar(request.AnoLetivo!.Value, request.Serie!, request.Nome!, request.Turno!.Value);
        await trabalho.SalvarAsync(ct);
        if (turma.Ativo != estavaAtiva)
        {
            await AuditarAsync(turma.Ativo ? TiposAuditoria.Reativacao : TiposAuditoria.Desativacao, turma, ct);
        }

        return turma.ToResponse(detalhe.UnidadePublicId, detalhe.UnidadeNome, detalhe.QuantidadeAlunos);
    }

    public async Task DesativarAsync(Guid id, CancellationToken ct)
    {
        await ObterVisivelAsync(id, ct);
        var turma = await turmas.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();
        if (!turma.Ativo)
        {
            return;
        }

        turma.Desativar(await turmas.TemAlunoAtivoAsync(turma.Id, ct));
        await trabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Desativacao, turma, ct);
    }

    private async Task<TurmaDetalhe> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        var detalhe = await turmas.ObterDetalheAsync(id, ct);
        return detalhe is not null && (contexto.UnidadeId is null || detalhe.Turma.UnidadeId == contexto.UnidadeId)
            ? detalhe
            : throw Erro.NaoEncontrado();
    }

    private async Task ExigirUnicidadeAsync(
        long unidadeId, SalvarTurmaRequest request, long? ignorarId, CancellationToken ct)
    {
        if (await turmas.ExisteAsync(
            unidadeId, request.AnoLetivo!.Value, request.Serie!.Trim(), request.Nome!.Trim(), request.Turno!.Value,
            ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe uma turma com este nome nesta unidade, ano, série e turno.");
        }
    }

    private Task AuditarAsync(string tipo, Turma turma, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, Tenant, Detalhe: $"turma {turma.PublicId}"),
            ct);
}
