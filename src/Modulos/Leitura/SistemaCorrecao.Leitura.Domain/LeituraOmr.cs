using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Leitura.Domain;

/// <summary>Uma execução do motor sobre o cartão (tabela <c>leitura</c>); reprocessar cria outra.</summary>
public sealed class LeituraOmr : EntidadeDeTenant
{
    public const int VersaoMotorMaxima = 40;

    public LeituraOmr(long tenantId, long cartaoId, int sequencia)
        : base(tenantId)
    {
        CartaoId = cartaoId;
        Sequencia = sequencia;
    }

    private LeituraOmr()
    {
    }

    public long CartaoId { get; private set; }

    public int Sequencia { get; private set; }

    public string VersaoMotor { get; init; } = string.Empty;

    public long LayoutVersaoId { get; init; }

    public int VersaoLayout { get; init; }

    public long? CalibracaoId { get; init; }

    public int VersaoCalibracao { get; init; }

    public bool RequerRevisao { get; init; }

    public decimal Confianca { get; init; }

    public decimal ConfiancaAlinhamento { get; init; }

    public double AlinhamentoA { get; init; }

    public double AlinhamentoB { get; init; }

    public double AlinhamentoTx { get; init; }

    public double AlinhamentoC { get; init; }

    public double AlinhamentoD { get; init; }

    public double AlinhamentoTy { get; init; }

    public DateTime LidaEm { get; init; }

    public int DuracaoMs { get; init; }
}

public sealed class QuestaoLida : EntidadeDeTenant
{
    public const int LetrasMaximo = 10;

    public QuestaoLida(long tenantId, int numero, ClassificacaoLida classificacao, string letras)
        : base(tenantId)
    {
        Numero = numero;
        Classificacao = classificacao;
        Letras = letras;
    }

    private QuestaoLida()
    {
    }

    public long LeituraId { get; private set; }

    public int Numero { get; private set; }

    public ClassificacaoLida Classificacao { get; private set; }

    /// <summary>Marcas válidas (marcadas, sem rasura).</summary>
    public string Letras { get; private set; } = string.Empty;

    public void Ligar(long leituraId) => LeituraId = leituraId;
}

/// <summary>Uma bolha; <see cref="Numero"/> 0 é o código de deficiência.</summary>
public sealed class MarcaLida : EntidadeDeTenant
{
    public MarcaLida(long tenantId, int numero, char letra)
        : base(tenantId)
    {
        Numero = numero;
        Letra = letra;
    }

    private MarcaLida()
    {
    }

    public long LeituraId { get; private set; }

    public int Numero { get; private set; }

    public char Letra { get; private set; }

    public decimal Preenchimento { get; init; }

    public decimal PreenchimentoAnel { get; init; }

    public bool Marcada { get; init; }

    public bool Duvidosa { get; init; }

    public bool Rasura { get; init; }

    public bool ForaDaBolha { get; init; }

    public void Ligar(long leituraId) => LeituraId = leituraId;
}

public sealed class FlagLida : EntidadeDeTenant
{
    public const int NomeMaximo = 60;

    public FlagLida(long tenantId, string nome, bool marcada, bool duvidosa, decimal preenchimento)
        : base(tenantId)
    {
        Nome = nome;
        Marcada = marcada;
        Duvidosa = duvidosa;
        Preenchimento = preenchimento;
    }

    private FlagLida()
    {
    }

    public long LeituraId { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public bool Marcada { get; private set; }

    public bool Duvidosa { get; private set; }

    public decimal Preenchimento { get; private set; }

    public void Ligar(long leituraId) => LeituraId = leituraId;
}

public sealed class AvisoDeLeitura : EntidadeDeTenant
{
    public const int TextoMaximo = 300;

    public AvisoDeLeitura(long tenantId, string texto)
        : base(tenantId)
        => Texto = texto.Length > TextoMaximo ? texto[..TextoMaximo] : texto;

    private AvisoDeLeitura()
    {
    }

    public long LeituraId { get; private set; }

    public string Texto { get; private set; } = string.Empty;

    public void Ligar(long leituraId) => LeituraId = leituraId;
}
