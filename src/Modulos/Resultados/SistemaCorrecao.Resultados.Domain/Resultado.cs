using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Domain;

/// <summary>
/// Nota de um aluno em um simulado (contrato, 1.5). É derivado: o recálculo apaga e grava de novo.
/// Simulado, aluno, cartão e turma são de outros módulos (ids internos, sem FK por enquanto).
/// </summary>
public sealed class Resultado : EntidadeDeTenant
{
    public const int MotivoMaximo = 200;
    public const int VersaoGabaritoTamanho = 64;

    private readonly List<ResultadoQuestao> _questoes = [];
    private readonly List<ResultadoDisciplina> _disciplinas = [];

    public Resultado(
        long tenantId,
        long simuladoId,
        long alunoId,
        long cartaoId,
        Guid cartaoPublicId,
        long turmaId,
        long unidadeId,
        Correcao correcao,
        string versaoGabarito,
        DateTime calculadoEm)
        : base(tenantId)
    {
        ArgumentNullException.ThrowIfNull(correcao);
        if (correcao.Situacao == SituacaoResultado.SemCartao)
        {
            throw new ArgumentException("Quem não tem cartão não tem resultado gravado.", nameof(correcao));
        }

        var temNota = correcao.Situacao == SituacaoResultado.Corrigido;
        if (temNota != (correcao.Nota is not null))
        {
            throw new ArgumentException("Só resultado corrigido tem nota, e todo corrigido tem.", nameof(correcao));
        }

        SimuladoId = simuladoId;
        AlunoId = alunoId;
        CartaoId = cartaoId;
        CartaoPublicId = cartaoPublicId;
        TurmaId = turmaId;
        UnidadeId = unidadeId;
        Situacao = correcao.Situacao;
        Motivo = correcao.Motivo;
        Nota = correcao.Nota;
        NotaMaxima = correcao.NotaMaxima;
        Acertos = correcao.Acertos;
        Erros = correcao.Erros;
        Brancos = correcao.Brancos;
        Rasuras = correcao.Rasuras;
        Anuladas = correcao.Anuladas;
        VersaoGabarito = versaoGabarito;
        CalculadoEm = calculadoEm;
        _questoes.AddRange(correcao.Questoes.Select(q => new ResultadoQuestao(q)));
        _disciplinas.AddRange(correcao.Disciplinas.Select(d => new ResultadoDisciplina(d)));
    }

    private Resultado()
    {
    }

    public long SimuladoId { get; private set; }

    public long AlunoId { get; private set; }

    public long CartaoId { get; private set; }

    /// <summary>Id público do cartão, guardado para a listagem não precisar reler a leitura.</summary>
    public Guid CartaoPublicId { get; private set; }

    public long TurmaId { get; private set; }

    public long UnidadeId { get; private set; }

    public SituacaoResultado Situacao { get; private set; }

    public string? Motivo { get; private set; }

    public decimal? Nota { get; private set; }

    public decimal? NotaMaxima { get; private set; }

    public int? Acertos { get; private set; }

    public int? Erros { get; private set; }

    public int? Brancos { get; private set; }

    public int? Rasuras { get; private set; }

    public int? Anuladas { get; private set; }

    /// <summary>Impressão do gabarito usado no cálculo (questões, pesos e anulações).</summary>
    public string VersaoGabarito { get; private set; } = string.Empty;

    public DateTime CalculadoEm { get; private set; }

    public IReadOnlyList<ResultadoQuestao> Questoes => _questoes;

    public IReadOnlyList<ResultadoDisciplina> Disciplinas => _disciplinas;
}
