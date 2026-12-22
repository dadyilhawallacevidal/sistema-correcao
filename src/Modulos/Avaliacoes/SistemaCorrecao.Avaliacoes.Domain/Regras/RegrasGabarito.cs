namespace SistemaCorrecao.Avaliacoes.Domain;

/// <summary>Regras puras do gabarito (contrato, 1.3; RN-24 e RN-25).</summary>
public static class RegrasGabarito
{
    public const int AlternativasMinimas = 2;
    public const int AlternativasMaximas = 5;
    public const int QuestoesMaximas = 200;
    public const int DisciplinaMaxima = 60;
    public const int AssuntoMaximo = 150;
    public const decimal PesoMaximo = 100;
    public const int CasasDoPeso = 3;

    private const string Letras = "ABCDE";

    /// <summary>Letras válidas para a quantidade de respostas da prova.</summary>
    public static string LetrasDe(int qtdAlternativas)
        => Letras[..Math.Clamp(qtdAlternativas, 0, AlternativasMaximas)];

    /// <summary>Uma letra da faixa, em maiúscula; nulo quando não é.</summary>
    public static char? Letra(string? texto, int qtdAlternativas)
        => texto is { Length: 1 } && LetrasDe(qtdAlternativas).Contains(char.ToUpperInvariant(texto[0]))
            ? char.ToUpperInvariant(texto[0])
            : null;

    /// <summary>0 a 100, com no máximo três casas (a coluna é <c>decimal(6,3)</c>).</summary>
    public static bool PesoValido(decimal peso)
        => peso >= 0 && peso <= PesoMaximo && decimal.Round(peso, CasasDoPeso) == peso;

    /// <summary>Todas as questões com peso, ou nenhuma.</summary>
    public static bool PesosCoerentes(IEnumerable<decimal?> pesos)
        => pesos.Select(p => p is not null).Distinct().Count() <= 1;
}
