using SistemaCorrecao.Avaliacoes.Contracts;

namespace SistemaCorrecao.Avaliacoes.Infra;

internal sealed class ConsultaAvaliacoesPendente : IConsultaAvaliacoes
{
    public Task<SimuladoRef?> SimuladoAsync(Guid publicId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IConsultaAvaliacoes.SimuladoAsync.");

    public Task<IReadOnlyList<SimuladoRef>> SimuladosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IConsultaAvaliacoes.SimuladosPorIdAsync.");

    public Task<SimuladoRef?> SimuladoPorCodigoAsync(int codigo, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IConsultaAvaliacoes.SimuladoPorCodigoAsync.");

    public Task<ProvaRef?> ProvaAsync(long simuladoId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IConsultaAvaliacoes.ProvaAsync.");

    public Task<IReadOnlyList<ParticipanteRef>> ParticipantesAsync(long simuladoId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IConsultaAvaliacoes.ParticipantesAsync.");

    public Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Avaliacoes: implementar IConsultaAvaliacoes.TemplateEmUsoAsync.");
}
