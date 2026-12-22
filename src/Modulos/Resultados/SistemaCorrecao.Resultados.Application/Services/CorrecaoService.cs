using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Resultados.Application.Jobs;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Services;

/// <summary>A porta que Leitura e Avaliações chamam depois de salvar.</summary>
public sealed class CorrecaoService(
    IConsultaAvaliacoes avaliacoes,
    IPedidoDeCorrecaoRepositorio pedidos,
    IFilaJobs fila) : ICorrecao
{
    public const string ReferenciaTipo = "Simulado";

    public async Task<Guid> SolicitarAsync(long simuladoId, long? alunoId, CancellationToken ct)
    {
        var simulado = (await avaliacoes.SimuladosPorIdAsync([simuladoId], ct)).FirstOrDefault()
            ?? throw Erro.NaoEncontrado();

        // Antes de enfileirar: um job que ainda está na fila já vai ler o que acabou de mudar.
        await pedidos.RegistrarAsync(simuladoId, alunoId ?? PedidoDeCorrecao.SimuladoInteiro, ct);

        return await fila.EnfileirarAsync(
            new NovoJob<CorrigirSimuladoParametros>(
                TipoJob.CorrigirSimulado, ReferenciaTipo, simulado.PublicId, new(simuladoId, alunoId))
            {
                ReaproveitarNaFila = true,
            },
            ct);
    }
}
