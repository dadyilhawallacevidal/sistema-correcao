namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>
/// Diz se um master é o do layout pelas bolhas impressas nele, para o caso em que o hash não responde (versão sem
/// <c>MasterHash</c>, como a da carga inicial, ou master reenviado).
/// </summary>
public static class ConferenciaPorDeteccao
{
    /// <summary>Percentual mínimo das bolhas do layout que a detecção tem de achar.</summary>
    public const int PercentualMinimo = 98;

    /// <summary>Distância máxima entre os centros, em raios da bolha prevista.</summary>
    public const double DistanciaEmRaios = 0.5;

    /// <param name="geometria">A do layout, no espaço do master normalizado.</param>
    /// <param name="detectados">Os anéis do master, no mesmo espaço.</param>
    public static bool Confere(GeometriaGerada geometria, IReadOnlyList<Circulo> detectados)
    {
        var (total, achadas) = (0, 0);
        foreach (var bolha in geometria.Circulos())
        {
            total++;
            var limite = DistanciaEmRaios * bolha.Raio;
            if (detectados.Any(d => ((d.X - bolha.X) * (d.X - bolha.X)) + ((d.Y - bolha.Y) * (d.Y - bolha.Y)) <= limite * limite))
            {
                achadas++;
            }
        }

        return total > 0 && achadas * 100 >= total * PercentualMinimo;
    }
}
