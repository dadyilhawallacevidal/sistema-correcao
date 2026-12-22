using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Leitura.Domain;

/// <summary>Um envio de PDFs digitalizados.</summary>
public sealed class Lote : EntidadeDeTenant
{
    public const int DescricaoMaxima = 150;
    public const int CodigoMaximo = 20;

    public Lote(long tenantId, string codigo, string? descricao, long? simuladoId, long enviadoPor, int totalPaginas)
        : base(tenantId)
    {
        Codigo = codigo;
        Descricao = descricao;
        SimuladoId = simuladoId;
        EnviadoPor = enviadoPor;
        TotalPaginas = totalPaginas;
    }

    private Lote()
    {
    }

    /// <summary><c>L-AAAAMMDD-NNN</c>, sequencial por cliente e dia.</summary>
    public string Codigo { get; private set; } = string.Empty;

    public string? Descricao { get; private set; }

    public long? SimuladoId { get; private set; }

    public FaseLote Fase { get; private set; } = FaseLote.Recebido;

    public long EnviadoPor { get; private set; }

    public int TotalPaginas { get; private set; }

    /// <summary>Último job <c>ProcessarLote</c> do lote.</summary>
    public Guid? JobId { get; private set; }

    public void DefinirJob(Guid jobId) => JobId = jobId;

    public void Dividir() => Fase = FaseLote.Dividindo;

    /// <summary><see cref="TotalPaginas"/> é o do envio: página que não saiu continua sendo esperada.</summary>
    public void IniciarLeitura() => Fase = FaseLote.Lendo;

    public void Falhar() => Fase = FaseLote.Falhou;
}

/// <summary>Um arquivo do envio, aceito ou recusado.</summary>
public sealed class LoteArquivo : EntidadeDeTenant
{
    public const int NomeMaximo = 255;
    public const int MotivoMaximo = 300;

    public LoteArquivo(long tenantId, long loteId, string nomeArquivo, long tamanhoBytes)
        : base(tenantId)
    {
        LoteId = loteId;
        NomeArquivo = nomeArquivo;
        TamanhoBytes = tamanhoBytes;
    }

    private LoteArquivo()
    {
    }

    public long LoteId { get; private set; }

    public string NomeArquivo { get; private set; } = string.Empty;

    public long TamanhoBytes { get; private set; }

    public string? Sha256 { get; private set; }

    public int? Paginas { get; private set; }

    public bool Aceito { get; private set; }

    public string? MotivoRecusa { get; private set; }

    /// <summary>Chave no armazenamento; só dos arquivos que passaram na conferência do envio.</summary>
    public string? Arquivo { get; private set; }

    public void Aceitar(string chave, string sha256, int paginas)
    {
        Arquivo = chave;
        Sha256 = sha256;
        Paginas = paginas;
        Aceito = true;
        MotivoRecusa = null;
    }

    public void Recusar(string motivo)
    {
        Aceito = false;
        MotivoRecusa = motivo.Length > MotivoMaximo ? motivo[..MotivoMaximo] : motivo;
    }

    /// <summary>Volta a valer o que foi recusado só na separação das páginas, para uma nova tentativa.</summary>
    public void Reativar()
    {
        if (Arquivo is not null)
        {
            Aceito = true;
            MotivoRecusa = null;
        }
    }
}
