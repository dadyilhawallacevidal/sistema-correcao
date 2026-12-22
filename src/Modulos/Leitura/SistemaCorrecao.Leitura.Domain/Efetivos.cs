using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Leitura.Domain;

/// <summary>Resposta efetiva de uma questão: sobrevive a reprocessamentos quando decidida por uma pessoa.</summary>
public sealed class CartaoResposta : EntidadeDeTenant
{
    public CartaoResposta(long tenantId, long cartaoId, int numero)
        : base(tenantId)
    {
        CartaoId = cartaoId;
        Numero = numero;
    }

    private CartaoResposta()
    {
    }

    public long CartaoId { get; private set; }

    public int Numero { get; private set; }

    public TipoResposta Resposta { get; private set; } = TipoResposta.Pendente;

    public char? Letra { get; private set; }

    public OrigemDaResposta Origem { get; private set; } = OrigemDaResposta.Motor;

    public long? RevisadoPor { get; private set; }

    public DateTime? RevisadoEm { get; private set; }

    /// <summary>Valor como aparece no histórico: a letra ou o nome da situação.</summary>
    public string Valor => Letra is { } letra ? letra.ToString() : Resposta.ToString();

    /// <summary>O motor nunca passa por cima de uma decisão humana.</summary>
    public void LidaPeloMotor(TipoResposta resposta, char? letra)
    {
        if (Origem == OrigemDaResposta.Motor)
        {
            (Resposta, Letra) = (resposta, letra);
        }
    }

    public void Decidir(TipoResposta resposta, char? letra, long usuarioId, DateTime em)
    {
        (Resposta, Letra) = (resposta, letra);
        Origem = OrigemDaResposta.Revisao;
        RevisadoPor = usuarioId;
        RevisadoEm = em;
    }
}

/// <summary>Campo do quadro do aplicador; <see cref="Marcada"/> nulo = pendente.</summary>
public sealed class CartaoFlag : EntidadeDeTenant
{
    public CartaoFlag(long tenantId, long cartaoId, string nome)
        : base(tenantId)
    {
        CartaoId = cartaoId;
        Nome = nome;
    }

    private CartaoFlag()
    {
    }

    public long CartaoId { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public bool? Marcada { get; private set; }

    public OrigemDaResposta Origem { get; private set; } = OrigemDaResposta.Motor;

    public long? RevisadoPor { get; private set; }

    public DateTime? RevisadoEm { get; private set; }

    public void LidaPeloMotor(bool? marcada)
    {
        if (Origem == OrigemDaResposta.Motor)
        {
            Marcada = marcada;
        }
    }

    public void Decidir(bool marcada, long usuarioId, DateTime em)
    {
        Marcada = marcada;
        Origem = OrigemDaResposta.Revisao;
        RevisadoPor = usuarioId;
        RevisadoEm = em;
    }
}

/// <summary>Histórico de decisões; só inserção.</summary>
public sealed class Revisao : EntidadeDeTenant
{
    public const int ValorMaximo = 100;
    public const int MotivoMaximo = 500;

    public Revisao(long tenantId, long cartaoId, AcaoRevisao acao, long usuarioId, DateTime em)
        : base(tenantId)
    {
        CartaoId = cartaoId;
        Acao = acao;
        UsuarioId = usuarioId;
        Em = em;
    }

    private Revisao()
    {
    }

    public long CartaoId { get; private set; }

    public AcaoRevisao Acao { get; private set; }

    public int? Numero { get; init; }

    public string? Flag { get; init; }

    public string? ValorAnterior { get; init; }

    public string? ValorNovo { get; init; }

    public string? Motivo { get; init; }

    public long UsuarioId { get; private set; }

    public DateTime Em { get; private set; }
}

/// <summary>Problema que impede o cartão de valer; no máximo um <c>Aberto</c> por cartão.</summary>
public sealed class Alerta : EntidadeDeTenant
{
    public const int MotivoMaximo = 40;
    public const int MatriculaMaxima = 20;

    public Alerta(long tenantId, long cartaoId, string motivo, string? matriculaLida = null, long? cartaoValidoId = null)
        : base(tenantId)
    {
        CartaoId = cartaoId;
        Motivo = motivo;
        Tipo = MotivosDeAlerta.TipoDe(motivo);
        MatriculaLida = matriculaLida;
        CartaoValidoId = cartaoValidoId;
    }

    private Alerta()
    {
    }

    public long CartaoId { get; private set; }

    public TipoAlerta Tipo { get; private set; }

    public string Motivo { get; private set; } = string.Empty;

    public SituacaoAlerta Situacao { get; private set; } = SituacaoAlerta.Aberto;

    public string? MatriculaLida { get; private set; }

    /// <summary>Só em <c>Duplicado</c>: o cartão que continua valendo.</summary>
    public long? CartaoValidoId { get; private set; }

    public long? ResolvidoPor { get; private set; }

    public DateTime? ResolvidoEm { get; private set; }

    public void Resolver(long? usuarioId, DateTime em) => Encerrar(SituacaoAlerta.Resolvido, usuarioId, em);

    public void Descartar(long usuarioId, DateTime em) => Encerrar(SituacaoAlerta.Descartado, usuarioId, em);

    private void Encerrar(SituacaoAlerta situacao, long? usuarioId, DateTime em)
    {
        Situacao = situacao;
        ResolvidoPor = usuarioId;
        ResolvidoEm = em;
    }
}
