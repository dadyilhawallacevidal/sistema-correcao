namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>
/// O desenho de um cartão (contrato <c>desenho-v1</c>): a fonte única do master impresso, da geometria de leitura e das
/// posições dos campos. Unidade: pontos do master (página A4 a 300 dpi), sempre inteiros.
/// </summary>
public sealed record DocumentoDesenho(
    int VersaoEsquema,
    PaginaDoDesenho Pagina,
    BolhaDoDesenho Bolha,
    IReadOnlyList<ElementoDoDesenho> Elementos)
{
    public const int VersaoAtual = 1;

    public static PaginaDoDesenho PaginaA4 { get; } = new(RegrasTemplate.LarguraNormalizada, RegrasTemplate.AlturaPadrao);

    /// <summary>Página em branco: o que o editor abre quando ainda não há desenho.</summary>
    public static DocumentoDesenho Vazio() => new(VersaoAtual, PaginaA4, new BolhaDoDesenho(), []);
}

public sealed record PaginaDoDesenho(int Largura, int Altura);

/// <summary>Raio e espessura do traço de todas as bolhas do cartão.</summary>
public sealed record BolhaDoDesenho(int Raio = BolhaDoDesenho.RaioPadrao, int Espessura = BolhaDoDesenho.EspessuraPadrao)
{
    public const int RaioPadrao = 23;
    public const int RaioMinimo = 14;
    public const int RaioMaximo = 44;
    public const int EspessuraPadrao = 3;
    public const double ProporcaoMinima = 0.06;
    public const double ProporcaoMaxima = 0.25;
}
