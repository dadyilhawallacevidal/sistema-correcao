namespace SistemaCorrecao.Templates.Domain;

/// <summary>Retângulo em pixels do master normalizado.</summary>
public readonly record struct Area(int X, int Y, int Largura, int Altura)
{
    public int Direita => X + Largura;

    public int Base => Y + Altura;

    public bool Dentro(Area externa) => X >= externa.X && Y >= externa.Y && Direita <= externa.Direita && Base <= externa.Base;

    public bool Toca(Circulo circulo)
    {
        var dx = circulo.X - Math.Clamp(circulo.X, X, Direita);
        var dy = circulo.Y - Math.Clamp(circulo.Y, Y, Base);
        return (dx * dx) + (dy * dy) < circulo.Raio * circulo.Raio;
    }
}

/// <summary>Bolha do layout.</summary>
public readonly record struct Circulo(double X, double Y, double Raio);
