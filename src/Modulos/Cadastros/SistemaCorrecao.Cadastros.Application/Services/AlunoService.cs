using SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Cadastros.Application.Factories;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;

namespace SistemaCorrecao.Cadastros.Application.Services;

/// <summary>Quem é restrito a uma unidade só alcança os alunos das turmas dela.</summary>
public sealed class AlunoService(
    IAlunoRepositorio alunos,
    ITurmaRepositorio turmas,
    IUnidadeDeTrabalho trabalho,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : IAlunoService
{
    private long Tenant => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    public async Task<ResultadoPaginado<AlunoResponse>> ListarAsync(FiltroAlunosRequest filtro, CancellationToken ct)
    {
        _ = Tenant;
        var pagina = await alunos.ListarAsync(
            ConsultaHelper.Interpretar(filtro),
            new FiltroDeAlunos(
                contexto.UnidadeId, filtro.UnidadeId, filtro.TurmaId, filtro.AnoLetivo, filtro.Situacao, filtro.Ativo),
            ct);

        return new ResultadoPaginado<AlunoResponse>(
            [.. pagina.Itens.Select(a => a.ToResponse())], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<AlunoResponse> ObterAsync(Guid id, CancellationToken ct)
        => (await ObterVisivelAsync(id, ct)).ToResponse();

    public async Task<AlunoResponse> CriarAsync(SalvarAlunoRequest request, CancellationToken ct)
    {
        var tenant = Tenant;
        var turma = await ObterTurmaAsync(request.TurmaId!.Value, ct);
        if (!turma.Ativo)
        {
            throw TurmaInvalida();
        }

        await ExigirMatriculaLivreAsync(request.Matricula!, null, ct);
        var aluno = AlunoFactory.Create(tenant, turma.Id, request);
        alunos.Adicionar(aluno);
        await trabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Criacao, aluno, ct);

        return await ObterAsync(aluno.PublicId, ct);
    }

    public async Task<AlunoResponse> AtualizarAsync(Guid id, SalvarAlunoRequest request, CancellationToken ct)
    {
        await ObterVisivelAsync(id, ct);
        var aluno = await alunos.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();
        var turma = await ObterTurmaAsync(request.TurmaId!.Value, ct);
        var ativo = request.Ativo ?? aluno.Ativo;

        // Turma inativa não recebe aluno nem tem aluno ativo.
        if (!turma.Ativo && (turma.Id != aluno.TurmaId || ativo))
        {
            throw TurmaInvalida();
        }

        var matricula = request.Matricula!.Trim();
        var trocouMatricula = !string.Equals(matricula, aluno.Matricula, StringComparison.Ordinal);
        if (trocouMatricula)
        {
            await ExigirMatriculaLivreAsync(matricula, aluno.Id, ct);
        }

        var estavaAtivo = aluno.Ativo;
        aluno.Atualizar(
            matricula, request.Nome!, request.DataNascimento, turma.Id, request.Situacao ?? SituacaoAluno.Ativo);
        if (ativo)
        {
            aluno.Ativar();
        }
        else
        {
            aluno.Desativar();
        }

        await trabalho.SalvarAsync(ct);
        if (trocouMatricula)
        {
            await AuditarAsync(TiposAuditoria.TrocaDeMatricula, aluno, ct);
        }

        if (aluno.Ativo != estavaAtivo)
        {
            await AuditarAsync(aluno.Ativo ? TiposAuditoria.Reativacao : TiposAuditoria.Desativacao, aluno, ct);
        }

        return await ObterAsync(id, ct);
    }

    public async Task DesativarAsync(Guid id, CancellationToken ct)
    {
        await ObterVisivelAsync(id, ct);
        var aluno = await alunos.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();
        if (!aluno.Ativo)
        {
            return;
        }

        aluno.Desativar();
        await trabalho.SalvarAsync(ct);
        await AuditarAsync(TiposAuditoria.Desativacao, aluno, ct);
    }

    private static ErroAplicacaoException TurmaInvalida() => Erro.Validacao("turmaId", "Informe uma turma ativa.");

    private async Task<AlunoDetalhe> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        _ = Tenant;
        var detalhe = await alunos.ObterDetalheAsync(id, ct);
        return detalhe is not null && (contexto.UnidadeId is null || detalhe.Turma.UnidadeId == contexto.UnidadeId)
            ? detalhe
            : throw Erro.NaoEncontrado();
    }

    /// <summary>Turma inexistente, de outro cliente ou fora do escopo é campo inválido, sem distinguir.</summary>
    private async Task<Turma> ObterTurmaAsync(Guid id, CancellationToken ct)
    {
        var turma = await turmas.ObterAsync(id, ct);
        return turma is not null && (contexto.UnidadeId is null || turma.UnidadeId == contexto.UnidadeId)
            ? turma
            : throw TurmaInvalida();
    }

    private async Task ExigirMatriculaLivreAsync(string matricula, long? ignorarId, CancellationToken ct)
    {
        if (await alunos.ExisteMatriculaAsync(matricula.Trim(), ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe um aluno com este número de matrícula.");
        }
    }

    private Task AuditarAsync(string tipo, Aluno aluno, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(
                tipo, contexto.Usuario.Id, contexto.Usuario.EmpresaId, Tenant, Detalhe: $"aluno {aluno.PublicId}"),
            ct);
}
