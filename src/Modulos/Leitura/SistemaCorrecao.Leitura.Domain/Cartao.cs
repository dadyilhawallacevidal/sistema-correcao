using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Leitura.Domain;

/// <summary>Quem é o aluno do cartão e de qual prova, até onde a identificação chegou.</summary>
public sealed record Identificacao(
    string? QrConteudo = null,
    long? SimuladoId = null,
    long? TemplateId = null,
    long? AlunoId = null,
    long? TurmaId = null,
    long? UnidadeId = null);

/// <summary>
/// Uma página digitalizada (contrato, 1.4 e 2.2). Toda mudança visível ao revisor incrementa
/// <see cref="Versao"/>, que é o controle de concorrência otimista.
/// </summary>
public sealed class Cartao : EntidadeDeTenant
{
    public const int QrMaximo = 200;
    public const int ErroMaximo = 300;
    public const int ChaveMaxima = 300;

    private static readonly EstadoCartao[] Reprocessaveis =
    [
        EstadoCartao.Lido, EstadoCartao.Revisado, EstadoCartao.RequerRevisao, EstadoCartao.Erro,
        EstadoCartao.NaoIdentificado, EstadoCartao.Duplicado,
    ];

    private static readonly EstadoCartao[] Identificaveis =
    [
        EstadoCartao.NaoIdentificado, EstadoCartao.Lido, EstadoCartao.Revisado, EstadoCartao.RequerRevisao,
    ];

    public Cartao(
        long tenantId, long numero, long loteId, long loteArquivoId, int pagina, long? simuladoId, string imagemPagina)
        : base(tenantId)
    {
        Numero = numero;
        LoteId = loteId;
        LoteArquivoId = loteArquivoId;
        Pagina = pagina;
        SimuladoId = simuladoId;
        ImagemPagina = imagemPagina;
    }

    private Cartao()
    {
    }

    /// <summary>Rótulo curto mostrado na tela; sequencial por cliente.</summary>
    public long Numero { get; private set; }

    public long LoteId { get; private set; }

    public long LoteArquivoId { get; private set; }

    /// <summary>Página dentro do arquivo, a partir de 1.</summary>
    public int Pagina { get; private set; }

    public EstadoCartao Estado { get; private set; } = EstadoCartao.Recebido;

    /// <summary>Entrada não confiável.</summary>
    public string? QrConteudo { get; private set; }

    public long? SimuladoId { get; private set; }

    public long? TemplateId { get; private set; }

    public long? AlunoId { get; private set; }

    public long? TurmaId { get; private set; }

    public long? UnidadeId { get; private set; }

    /// <summary>Igual a <see cref="AlunoId"/> só no cartão que vale para o aluno (RN-16); único no banco.</summary>
    public long? AlunoValidoId { get; private set; }

    public bool IdentificacaoManual { get; private set; }

    /// <summary>Um revisor confirmou o cartão; a decisão sobrevive ao reprocessamento.</summary>
    public bool Confirmado { get; private set; }

    public long? LeituraAtualId { get; private set; }

    public int Versao { get; private set; } = 1;

    /// <summary>Sem dado pessoal.</summary>
    public string? MensagemDeErro { get; private set; }

    public string ImagemPagina { get; private set; } = string.Empty;

    public string? ImagemAlinhada { get; private set; }

    public bool AguardaLeitura => Estado is EstadoCartao.Recebido or EstadoCartao.Processando;

    public bool Revisavel => Estado is EstadoCartao.RequerRevisao or EstadoCartao.Lido or EstadoCartao.Revisado;

    /// <summary>Aceita <c>Erro</c> porque reprocessar o job que falhou lê o cartão de novo.</summary>
    public void IniciarLeitura()
    {
        if (!AguardaLeitura && Estado != EstadoCartao.Erro)
        {
            throw EstadoInvalido();
        }

        Estado = EstadoCartao.Processando;
        MensagemDeErro = null;
    }

    /// <summary>Fim do job de leitura: grava o que foi descoberto e sobe a versão (adendo, Leitura 3).</summary>
    public void ConcluirLeitura(
        Identificacao identificacao, EstadoCartao estado, long? alunoValidoId, long? leituraId, string? imagemAlinhada)
    {
        QrConteudo = identificacao.QrConteudo is { Length: > QrMaximo } longo ? longo[..QrMaximo] : identificacao.QrConteudo;
        SimuladoId = identificacao.SimuladoId;
        TemplateId = identificacao.TemplateId;
        AlunoId = identificacao.AlunoId;
        TurmaId = identificacao.TurmaId;
        UnidadeId = identificacao.UnidadeId;
        Estado = estado;
        AlunoValidoId = alunoValidoId;
        LeituraAtualId = leituraId;
        // Voltou para a fila: a confirmação anterior não vale mais para o que está pendente.
        Confirmado &= estado != EstadoCartao.RequerRevisao;
        ImagemAlinhada = imagemAlinhada;
        MensagemDeErro = null;
        Versao++;
    }

    public void Falhar(string mensagem)
    {
        Estado = EstadoCartao.Erro;
        MensagemDeErro = mensagem.Length > ErroMaximo ? mensagem[..ErroMaximo] : mensagem;
        Versao++;
    }

    /// <summary>A leitura foi abandonada: o cartão volta ao estado que tinha, com o que já se sabia dele.</summary>
    public void ManterEstado(EstadoCartao estado, string? mensagemDeErro = null)
    {
        if (!AguardaLeitura && Estado != EstadoCartao.Erro)
        {
            throw EstadoInvalido();
        }

        Estado = estado;
        MensagemDeErro = estado == EstadoCartao.Erro ? mensagemDeErro : null;
        Versao++;
    }

    public void Reprocessar()
    {
        if (!Reprocessaveis.Contains(Estado))
        {
            throw EstadoInvalido();
        }

        Estado = EstadoCartao.Recebido;
        MensagemDeErro = null;
        Versao++;
    }

    /// <summary>Identificação feita por uma pessoa; vale também nos reprocessamentos.</summary>
    public void Identificar(long simuladoId, long alunoId, long turmaId, long unidadeId)
    {
        ExigirIdentificavel();
        if (SimuladoId != simuladoId)
        {
            TemplateId = null;
        }

        SimuladoId = simuladoId;
        AlunoId = alunoId;
        TurmaId = turmaId;
        UnidadeId = unidadeId;
        AlunoValidoId = null;
        IdentificacaoManual = true;
        Confirmado = false;
        Estado = EstadoCartao.Recebido;
        Versao++;
    }

    public void ExigirIdentificavel()
    {
        if (!Identificaveis.Contains(Estado))
        {
            throw EstadoInvalido();
        }
    }

    public void ExigirRevisavel()
    {
        if (!Revisavel)
        {
            throw EstadoInvalido();
        }
    }

    public void RegistrarDecisao()
    {
        ExigirRevisavel();
        Versao++;
    }

    public void Confirmar(bool temPendencia)
    {
        if (Estado != EstadoCartao.RequerRevisao)
        {
            throw EstadoInvalido();
        }

        if (temPendencia)
        {
            throw Erro.Pendencias("Há questões ou campos do quadro sem decisão.");
        }

        Estado = EstadoCartao.Revisado;
        Confirmado = true;
        Versao++;
    }

    public void Descartar()
    {
        if (Estado is EstadoCartao.Processando or EstadoCartao.Descartado)
        {
            throw EstadoInvalido();
        }

        Estado = EstadoCartao.Descartado;
        AlunoValidoId = null;
        Versao++;
    }

    public void TornarValido(EstadoCartao estado)
    {
        if (Estado != EstadoCartao.Duplicado)
        {
            throw EstadoInvalido();
        }

        Estado = estado;
        AlunoValidoId = AlunoId;
        Versao++;
    }

    /// <summary>Outro cartão do aluno passou a valer.</summary>
    public void PerderValidade()
    {
        Estado = EstadoCartao.Duplicado;
        AlunoValidoId = null;
        Versao++;
    }

    public void ExigirVersao(int versao)
    {
        if (versao != Versao)
        {
            throw Erro.Conflito("O cartão foi alterado por outra pessoa. Recarregue e tente de novo.");
        }
    }

    private static ErroAplicacaoException EstadoInvalido()
        => Erro.EstadoInvalido("A ação não é permitida no estado atual do cartão.");
}
