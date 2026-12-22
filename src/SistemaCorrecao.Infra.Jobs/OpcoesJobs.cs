namespace SistemaCorrecao.Infra.Jobs;

/// <summary>Seção <c>Jobs</c> (variáveis <c>Jobs__*</c>).</summary>
public sealed class OpcoesJobs
{
    public const string Secao = "Jobs";

    /// <summary>Este processo executa jobs. Desligado, só enfileira.</summary>
    public bool Servidor { get; set; } = true;

    public string Fila { get; set; } = "default";

    /// <summary>Jobs simultâneos neste processo.</summary>
    public int Trabalhadores { get; set; } = 4;

    public int IntervaloDeConsultaMs { get; set; } = 2000;

    /// <summary>Espera antes da segunda tentativa; a terceira espera quatro vezes mais.</summary>
    public int EsperaDeTentativaSegundos { get; set; } = 30;
}
