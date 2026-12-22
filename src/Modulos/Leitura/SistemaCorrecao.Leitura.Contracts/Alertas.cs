using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Contracts;

public sealed class FiltroDeAlertasRequest : ParametrosListagem
{
    public TipoAlerta? Tipo { get; set; }

    public SituacaoAlerta? Situacao { get; set; }

    public Guid? SimuladoId { get; set; }

    public Guid? UnidadeId { get; set; }

    public Guid? LoteId { get; set; }
}

public sealed class FiltroDoResumoRequest
{
    public Guid? SimuladoId { get; set; }

    public Guid? UnidadeId { get; set; }

    public Guid? LoteId { get; set; }
}

public sealed record AlertaItem(
    Guid Id,
    TipoAlerta Tipo,
    string Motivo,
    SituacaoAlerta Situacao,
    Guid CartaoId,
    long CartaoNumero,
    string? MatriculaLida,
    string? UnidadeNome,
    int CartaoVersao,
    Guid? CartaoValidoId,
    DateTime CriadoEm);

public sealed record ResumoDeAlertas(
    int Revisao,
    int QrIlegivel,
    int AlunoDesconhecido,
    int Duplicado,
    int TemplateIncompativel,
    int Erro);
