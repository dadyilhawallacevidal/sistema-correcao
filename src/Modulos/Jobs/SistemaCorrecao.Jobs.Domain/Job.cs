using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;

namespace SistemaCorrecao.Jobs.Domain;

/// <summary>Trabalho em segundo plano de um cliente (contrato, 1.6 e 2.4).</summary>
public sealed class Job : EntidadeDeTenant
{
    public const int ErroMaximo = 300;
    public const int ReferenciaTipoMaximo = 40;
    public const int TentativasMaximas = 3;

    public Job(
        TipoJob tipo,
        string referenciaTipo,
        Guid referenciaId,
        string parametros,
        long? criadoPor,
        long? unidadeId,
        long? paiId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenciaTipo);
        Tipo = tipo;
        ReferenciaTipo = referenciaTipo;
        ReferenciaId = referenciaId;
        Parametros = parametros;
        CriadoPor = criadoPor;
        UnidadeId = unidadeId;
        PaiId = paiId;
    }

    private Job()
    {
    }

    public TipoJob Tipo { get; private set; }

    public EstadoJob Estado { get; private set; } = EstadoJob.NaFila;

    public string ReferenciaTipo { get; private set; } = string.Empty;

    public Guid ReferenciaId { get; private set; }

    public string Parametros { get; private set; } = string.Empty;

    public int Total { get; private set; }

    public int Processados { get; private set; }

    public int Falhas { get; private set; }

    public string? Erro { get; private set; }

    public int Tentativas { get; private set; }

    /// <summary>Usuário que enfileirou; o job roda no nome dele.</summary>
    public long? CriadoPor { get; private set; }

    /// <summary>Unidade à qual quem enfileirou estava restrito.</summary>
    public long? UnidadeId { get; private set; }

    public long? PaiId { get; private set; }

    /// <summary>O pai já somou este filho; reprocessar não conta duas vezes.</summary>
    public bool ContadoNoPai { get; private set; }

    public DateTime? IniciadoEm { get; private set; }

    public DateTime? ConcluidoEm { get; private set; }

    public string? HangfireId { get; private set; }

    public bool Terminado => Estado is EstadoJob.Concluido or EstadoJob.Falhou;

    public bool Reprocessavel => Estado == EstadoJob.Falhou || (Estado == EstadoJob.Concluido && Falhas > 0);

    public void Entregue(string hangfireId) => HangfireId = hangfireId;

    public void Iniciar(DateTime agora)
    {
        Estado = EstadoJob.Processando;
        IniciadoEm ??= agora;
        Tentativas++;
    }

    public void Concluir(DateTime agora)
    {
        Estado = EstadoJob.Concluido;
        Erro = null;
        ConcluidoEm = agora;
    }

    /// <summary>Volta para a fila depois de falha transitória.</summary>
    public void Repetir(string erro)
    {
        Estado = EstadoJob.NaFila;
        Erro = Cortar(erro);
    }

    public void Falhar(string erro, DateTime agora)
    {
        Estado = EstadoJob.Falhou;
        Erro = Cortar(erro);
        ConcluidoEm = agora;
    }

    public void MarcarContadoNoPai() => ContadoNoPai = true;

    public void Reiniciar()
    {
        Estado = EstadoJob.NaFila;
        Total = Processados = Falhas = Tentativas = 0;
        Erro = null;
        IniciadoEm = ConcluidoEm = null;
    }

    private static string Cortar(string erro) => erro.Length <= ErroMaximo ? erro : erro[..ErroMaximo];
}
