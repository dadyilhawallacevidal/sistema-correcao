using SistemaCorrecao.Avaliacoes.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Avaliacoes.Application.Factories;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Avaliacoes.Application.Services;

/// <summary>Porta de leitura para os outros módulos: cliente ativo, sem escopo de unidade.</summary>
public sealed class ConsultaAvaliacoes(
    ISimuladoRepositorio simulados,
    IProvaRepositorio provas,
    IParticipanteRepositorio participantes) : IConsultaAvaliacoes
{
    public async Task<SimuladoRef?> SimuladoAsync(Guid publicId, CancellationToken ct)
        => (await simulados.ObterAsync(publicId, ct))?.ToRef();

    public async Task<IReadOnlyList<SimuladoRef>> SimuladosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => ids.Count == 0 ? [] : [.. (await simulados.ListarPorIdAsync(ids, ct)).Select(s => s.ToRef())];

    public async Task<SimuladoRef?> SimuladoPorCodigoAsync(int codigo, CancellationToken ct)
        => (await simulados.ObterPorCodigoAsync(codigo, ct))?.ToRef();

    public async Task<ProvaRef?> ProvaAsync(long simuladoId, CancellationToken ct)
        => (await provas.ObterDoSimuladoAsync(simuladoId, ct))?.ToRef();

    public async Task<IReadOnlyList<ParticipanteRef>> ParticipantesAsync(long simuladoId, CancellationToken ct)
        => [.. (await participantes.ListarAsync(simuladoId, ct)).Select(p => p.ToRef())];

    public async Task<ParticipanteRef?> ParticipanteAsync(long simuladoId, long alunoId, CancellationToken ct)
        => (await participantes.ObterAsync(simuladoId, alunoId, ct))?.ToRef();

    public Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct)
        => provas.TemplateEmUsoAsync(templateId, ct);
}

/// <summary>Porta do <c>POST /recalcular</c> para consumir o marcador deixado pela alteração do gabarito.</summary>
public sealed class RecalculoPendenteDaProva(IProvaRepositorio provas) : IRecalculoPendente
{
    public async Task<int?> LerAsync(long simuladoId, CancellationToken ct)
        => await provas.ObterDoSimuladoAsync(simuladoId, ct) is { RecalculoPendente: true } prova ? prova.Revisao : null;

    public Task ConcluirAsync(long simuladoId, int revisao, CancellationToken ct)
        => provas.ConcluirRecalculoAsync(simuladoId, revisao, ct);
}

/// <summary>Porta de escrita usada pela leitura (e pela geração de cartões).</summary>
public sealed class ParticipacaoAvaliacoes(
    IProvaRepositorio provas,
    IParticipanteRepositorio participantes,
    ITenantAtual tenant) : IParticipacaoAvaliacoes
{
    public async Task<long> FixarLayoutAsync(long simuladoId, long layoutPublicadoId, CancellationToken ct)
        => await provas.FixarLayoutAsync(simuladoId, layoutPublicadoId, ct) ?? throw Erro.NaoEncontrado();

    public async Task<ParticipanteRef> GarantirParticipanteAsync(
        long simuladoId, long alunoId, long turmaId, long unidadeId, CancellationToken ct)
    {
        var cliente = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        var novo = ParticipanteFactory.Create(cliente, simuladoId, alunoId, turmaId, unidadeId);
        return (await participantes.ObterOuGravarAsync(novo, ct)).ToRef();
    }
}
