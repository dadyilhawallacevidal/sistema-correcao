namespace SistemaCorrecao.Compartilhado.Paginacao;

/// <summary>Parâmetros comuns das listagens (contrato, seção 1.3).</summary>
public class ParametrosListagem
{
    public const int TamanhoMaximo = 100;

    public int Pagina { get; set; } = 1;

    public int Tamanho { get; set; } = 20;

    public string? Busca { get; set; }

    public string? Ordenar { get; set; }
}

public sealed record ResultadoPaginado<T>(IReadOnlyList<T> Itens, int Total, int Pagina, int Tamanho);

/// <summary>Uma página vinda do repositório, antes do mapeamento para a resposta.</summary>
public sealed record Pagina<T>(IReadOnlyList<T> Itens, int Total);

/// <summary>Consulta já interpretada, pronta para o repositório.</summary>
public sealed record Consulta(int Pular, int Pegar, string? Busca, string Campo, bool Decrescente);

public static class ConsultaHelper
{
    public const string CampoPadrao = "nome";

    public static Consulta Interpretar(ParametrosListagem parametros, string ordenacaoPadrao = CampoPadrao)
    {
        var ordenar = string.IsNullOrWhiteSpace(parametros.Ordenar) ? ordenacaoPadrao : parametros.Ordenar.Trim();
        var decrescente = ordenar.StartsWith('-');
        var pular = (long)(parametros.Pagina - 1) * parametros.Tamanho;

        return new Consulta(
            (int)Math.Min(pular, int.MaxValue),
            parametros.Tamanho,
            string.IsNullOrWhiteSpace(parametros.Busca) ? null : parametros.Busca.Trim(),
            decrescente ? ordenar[1..] : ordenar,
            decrescente);
    }
}
