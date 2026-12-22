using FluentValidation;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Validacao;
using SistemaCorrecao.Jobs.Contracts;
using SistemaCorrecao.Jobs.Domain;

namespace SistemaCorrecao.Jobs.Application;

public sealed class FiltroJobsRequestValidator : ValidadorDeListagem<FiltroJobsRequest>
{
    public FiltroJobsRequestValidator()
        : base("criadoEm")
    {
        RuleFor(x => x.Tipo).IsInEnum().WithMessage("Tipo de job desconhecido.");
        RuleFor(x => x.Estado).IsInEnum().WithMessage("Estado de job desconhecido.");
    }
}

public static class JobExtensions
{
    public static JobResponse ToResponse(this Job job) => new(
        job.PublicId,
        job.Tipo,
        job.Estado,
        new ReferenciaJobResponse(job.ReferenciaTipo, job.ReferenciaId),
        job.Total,
        job.Processados,
        job.Falhas,
        job.Erro,
        job.Tentativas,
        job.CriadoEm,
        job.AtualizadoEm,
        job.ConcluidoEm);
}

/// <summary>Quem é restrito a uma unidade só alcança os jobs que ele mesmo enfileirou.</summary>
public sealed class JobService(
    IJobRepositorio jobs,
    IFilaJobs fila,
    IEnumerable<DefinicaoDeJob> definicoes,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : IJobService
{
    private long? SomenteCriadosPor => contexto.UnidadeId is null ? null : contexto.Usuario.Id;

    public async Task<ResultadoPaginado<JobResponse>> ListarAsync(FiltroJobsRequest filtro, CancellationToken ct)
    {
        var pagina = await jobs.ListarAsync(
            ConsultaHelper.Interpretar(filtro, "-criadoEm"),
            new FiltroJobs(filtro.Tipo, filtro.Estado, filtro.ReferenciaId, SomenteCriadosPor),
            ct);

        return new ResultadoPaginado<JobResponse>(
            [.. pagina.Itens.Select(j => j.ToResponse())], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<JobResponse> ObterAsync(Guid id, CancellationToken ct) => (await ObterVisivelAsync(id, ct)).ToResponse();

    public async Task<JobReprocessadoResponse> ReprocessarAsync(Guid id, CancellationToken ct)
    {
        var job = await ObterVisivelAsync(id, ct);
        var definicao = definicoes.LastOrDefault(d => d.Tipo == job.Tipo)
            ?? throw Erro.EstadoInvalido("Este tipo de job não pode ser reprocessado.");
        if (contexto.Usuario.Perfil < definicao.PerfilParaReprocessar)
        {
            throw Erro.AcessoNegado("Reprocessar exige o perfil da ação original.");
        }

        await fila.ReprocessarAsync(id, ct);
        await auditoria.RegistrarAsync(
            new EventoAuditoria(
                TiposAuditoria.Reprocessamento, contexto.Usuario.Id, contexto.Usuario.EmpresaId, contexto.TenantId, Detalhe: "job"),
            ct);

        return new JobReprocessadoResponse(id, EstadoJob.NaFila);
    }

    private async Task<Job> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        var job = await jobs.ObterAsync(id, ct);
        return job is not null && (SomenteCriadosPor is not { } usuario || job.CriadoPor == usuario)
            ? job
            : throw Erro.NaoEncontrado();
    }
}
