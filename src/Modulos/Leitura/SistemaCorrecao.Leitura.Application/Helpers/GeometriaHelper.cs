using OmrEngine.Contracts;
using SistemaCorrecao.Leitura.Contracts;

namespace SistemaCorrecao.Leitura.Application.Helpers;

/// <summary>Retângulos no espaço do layout, que é o da imagem alinhada.</summary>
public static class GeometriaHelper
{
    public static Regiao DaBolha(BolhaLayout bolha) => Envolver([bolha], 0);

    /// <param name="bolhas">Ao menos uma.</param>
    /// <param name="margem">Em raios de bolha.</param>
    /// <param name="bolhas">Bolhas a envolver.</param>
    public static Regiao Envolver(IReadOnlyCollection<BolhaLayout> bolhas, double margem)
    {
        var folga = margem * bolhas.Max(b => b.Raio);
        var x0 = Math.Max(0, (int)Math.Floor(bolhas.Min(b => b.X - b.Raio) - folga));
        var y0 = Math.Max(0, (int)Math.Floor(bolhas.Min(b => b.Y - b.Raio) - folga));
        var x1 = (int)Math.Ceiling(bolhas.Max(b => b.X + b.Raio) + folga);
        var y1 = (int)Math.Ceiling(bolhas.Max(b => b.Y + b.Raio) + folga);
        return new Regiao(x0, y0, x1 - x0, y1 - y0);
    }
}
