namespace SistemaCorrecao.Compartilhado.Web;

/// <summary>Endereço do painel do Hangfire e o cookie que o autentica.</summary>
public static class PainelDeJobs
{
    public const string Caminho = "/hangfire";
    public const string Cookie = "sc_painel";
}
