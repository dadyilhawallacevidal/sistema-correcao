using SistemaCorrecao.Avaliacoes.Contracts;

namespace SistemaCorrecao.Avaliacoes.Infra;

internal sealed class ParticipacaoAvaliacoesPendente : IParticipacaoAvaliacoes
{
    public Task<long> FixarLayoutAsync(long simuladoId, long layoutPublicadoId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IParticipacaoAvaliacoes.FixarLayoutAsync.");

    public Task<ParticipanteRef> GarantirParticipanteAsync(long simuladoId, long alunoId, long turmaId, long unidadeId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IParticipacaoAvaliacoes.GarantirParticipanteAsync.");
}
