namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>
/// Diz se um master é o do layout pelas bolhas impressas nele, para o caso em que o hash não responde (versão sem
/// <c>MasterHash</c>, como a da carga inicial, ou master reenviado).
/// </summary>
/// <remarks>Layouts quase iguais (37 e 38 questões) diferem em poucas bolhas e conferem entre si.</remarks>
public static class ConferenciaPorDeteccao
{
    /// <summary>Percentual mínimo das bolhas do layout que a detecção tem de achar.</summary>
    public const int PercentualMinimo = 98;

    /// <summary>Distância máxima entre os centros, em raios da bolha prevista.</summary>
    public const double DistanciaEmRaios = 0.5;

    /// <summary>
    /// Anéis do master sem bolha no layout, no máximo, em percentual do total do layout: um cartão com mais questões
    /// contém as bolhas do menor e não pode passar por ele.
    /// </summary>
    public const int PercentualMaximoDeSobras = 10;

    /// <param name="geometria">A do layout, no espaço do master normalizado.</param>
    /// <param name="detectados">Os anéis do master, no mesmo espaço.</param>
    public static bool Confere(GeometriaGerada geometria, IReadOnlyList<Circulo> detectados)
    {
        var bolhas = geometria.Circulos().ToList();
        bool Coincide(Circulo bolha, Circulo detectado)
        {
            var limite = DistanciaEmRaios * bolha.Raio;
            var (dx, dy) = (detectado.X - bolha.X, detectado.Y - bolha.Y);
            return (dx * dx) + (dy * dy) <= limite * limite;
        }

        var achadas = bolhas.Count(b => detectados.Any(d => Coincide(b, d)));
        var sobras = detectados.Count(d => !bolhas.Any(b => Coincide(b, d)));
        return bolhas.Count > 0 && achadas * 100 >= bolhas.Count * PercentualMinimo
            && sobras * 100 <= bolhas.Count * PercentualMaximoDeSobras;
    }
}
