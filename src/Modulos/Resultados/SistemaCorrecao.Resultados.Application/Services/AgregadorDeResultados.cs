using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Services;

public sealed record MediaDeDisciplina(string Disciplina, decimal Media);

public sealed record Agregado(
    int Participantes,
    int Corrigidos,
    int NaoCorrigidos,
    int Pendentes,
    int SemCartao,
    int Erros,
    decimal? Media,
    decimal? Menor,
    decimal? Maior,
    IReadOnlyList<int> Distribuicao,
    IReadOnlyList<MediaDeDisciplina> Disciplinas);

/// <summary>Médias e distribuição de um grupo de participantes; só <c>Corrigido</c> entra nas notas.</summary>
public static class AgregadorDeResultados
{
    private const int Faixas = 5;

    /// <param name="grupo">Um item por participante; nulo = sem cartão.</param>
    public static Agregado Resumir(IReadOnlyCollection<Resultado?> grupo)
    {
        ArgumentNullException.ThrowIfNull(grupo);

        var corrigidos = grupo.Where(r => r?.Situacao == SituacaoResultado.Corrigido).Select(r => r!).ToList();
        var notas = corrigidos.Select(r => r.Nota!.Value).ToList();
        var distribuicao = new int[Faixas];
        foreach (var resultado in corrigidos)
        {
            distribuicao[Faixa(resultado.Nota!.Value, resultado.NotaMaxima ?? 0)]++;
        }

        return new Agregado(
            grupo.Count,
            corrigidos.Count,
            grupo.Count(r => r?.Situacao == SituacaoResultado.NaoCorrigido),
            grupo.Count(r => r?.Situacao == SituacaoResultado.Pendente),
            grupo.Count(r => r is null),
            grupo.Count(r => r?.Situacao == SituacaoResultado.Erro),
            Media(notas),
            notas.Count == 0 ? null : notas.Min(),
            notas.Count == 0 ? null : notas.Max(),
            distribuicao,
            [.. corrigidos
                .SelectMany(r => r.Disciplinas)
                .GroupBy(d => d.Disciplina)
                .Select(g => new MediaDeDisciplina(g.Key, Media([.. g.Select(d => d.Nota)])!.Value))]);
    }

    /// <summary>Percentual com duas casas; nulo sem ninguém corrigido.</summary>
    public static decimal? Percentual(int parte, int total)
        => total == 0 ? null : Math.Round(100m * parte / total, 2, MidpointRounding.AwayFromZero);

    private static decimal? Media(IReadOnlyCollection<decimal> valores)
        => valores.Count == 0 ? null : Math.Round(valores.Sum() / valores.Count, 2, MidpointRounding.AwayFromZero);

    /// <summary><c>nota / notaMaxima × 10</c> em <c>[0,2) [2,4) [4,6) [6,8) [8,10]</c>.</summary>
    private static int Faixa(decimal nota, decimal maxima)
        => maxima <= 0 ? 0 : Math.Min(Faixas - 1, (int)Math.Floor(nota * Faixas / maxima));
}
