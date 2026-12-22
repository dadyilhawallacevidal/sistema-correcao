namespace SistemaCorrecao.Leitura.Application.Jobs;

/// <summary>Só ids: os parâmetros do job ficam gravados.</summary>
public sealed record ParametrosProcessarLote(Guid LoteId);

public sealed record ParametrosLerCartao(Guid CartaoId);

public static class ReferenciasDeJob
{
    public const string Lote = "Lote";
    public const string Cartao = "Cartao";
}
