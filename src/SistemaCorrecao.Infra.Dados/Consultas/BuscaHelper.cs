namespace SistemaCorrecao.Infra.Dados.Consultas;

public static class BuscaHelper
{
    public const string Escape = "\\";

    /// <summary>Padrão de LIKE "contém", com os curingas do usuário neutralizados.</summary>
    public static string Contem(string termo)
        => $"%{termo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";
}
