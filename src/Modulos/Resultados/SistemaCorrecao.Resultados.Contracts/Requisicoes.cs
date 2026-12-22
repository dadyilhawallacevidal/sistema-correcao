using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Resultados.Contracts;

/// <summary>Filtros da listagem de resultados (item 69).</summary>
public sealed class FiltroResultadosRequest : ParametrosListagem
{
    public Guid? UnidadeId { get; set; }

    public Guid? TurmaId { get; set; }

    public SituacaoResultado? Situacao { get; set; }
}

/// <summary>Filtros por unidade e turma das exportações (68) e do resumo (71).</summary>
public sealed class FiltroEscopoRequest
{
    public Guid? UnidadeId { get; set; }

    public Guid? TurmaId { get; set; }
}

/// <summary>Resumo por turma (72).</summary>
public sealed class FiltroResumoTurmasRequest : ParametrosListagem
{
    public Guid? UnidadeId { get; set; }
}

/// <summary>Resumo por unidade (73).</summary>
public sealed class FiltroResumoUnidadesRequest : ParametrosListagem;
