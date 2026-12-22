using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Jobs;

/// <summary>Só ids: os parâmetros do job ficam gravados.</summary>
public sealed record ParametrosProcessarLote(Guid LoteId);

/// <param name="SimuladoAnterior">Simulado em que o cartão valia quando o job foi enfileirado.</param>
/// <param name="AlunoAnterior">Aluno para quem ele valia: a nota muda mesmo que o cartão deixe de ser dele.</param>
public sealed record ParametrosLerCartao(Guid CartaoId, long? SimuladoAnterior = null, long? AlunoAnterior = null)
{
    public static ParametrosLerCartao De(Cartao cartao) => cartao.AlunoValidoId is { } aluno
        ? new(cartao.PublicId, cartao.SimuladoId, aluno)
        : new(cartao.PublicId);
}

public static class ReferenciasDeJob
{
    public const string Lote = "Lote";
    public const string Cartao = "Cartao";
}
