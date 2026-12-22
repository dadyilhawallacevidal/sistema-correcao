using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Avaliacoes.Contracts;

public sealed record QuestaoRequest(
    int? Numero,
    string? Gabarito,
    string? Disciplina,
    string? Assunto,
    decimal? Peso,
    bool? Anulada);

public sealed record SalvarProvaRequest(
    Guid? TemplateId,
    int? QtdAlternativas,
    int? QtdQuestoes,
    IReadOnlyList<QuestaoRequest>? Questoes);

/// <summary>Só os campos enviados mudam; os <c>...Informado</c> distinguem <c>null</c> de ausente.</summary>
public sealed class AtualizarQuestaoRequest
{
    private readonly string? _gabarito;
    private readonly string? _disciplina;
    private readonly string? _assunto;
    private readonly decimal? _peso;

    public string? Gabarito
    {
        get => _gabarito;
        init
        {
            _gabarito = value;
            GabaritoInformado = true;
        }
    }

    public string? Disciplina
    {
        get => _disciplina;
        init
        {
            _disciplina = value;
            DisciplinaInformada = true;
        }
    }

    public string? Assunto
    {
        get => _assunto;
        init
        {
            _assunto = value;
            AssuntoInformado = true;
        }
    }

    public decimal? Peso
    {
        get => _peso;
        init
        {
            _peso = value;
            PesoInformado = true;
        }
    }

    public bool? Anulada { get; init; }

    public string? Motivo { get; init; }

    public bool GabaritoInformado { get; private set; }

    public bool DisciplinaInformada { get; private set; }

    public bool AssuntoInformado { get; private set; }

    public bool PesoInformado { get; private set; }
}

public sealed record QuestaoResponse(
    int Numero,
    string? Gabarito,
    string Disciplina,
    string? Assunto,
    decimal? Peso,
    bool Anulada);

public sealed record ProvaResponse(
    Guid TemplateId,
    string TemplateNome,
    int QtdAlternativas,
    int QtdQuestoes,
    Guid? LayoutVersaoId,
    decimal? PesoTotal,
    IReadOnlyList<QuestaoResponse> Questoes);

/// <param name="JobId">Nulo quando não há recálculo (resposta 200).</param>
public sealed record QuestaoAlteradaResponse(QuestaoResponse Questao, Guid? JobId);

public sealed record HistoricoResponse(
    int Numero,
    string Campo,
    string? ValorAnterior,
    string? ValorNovo,
    string Motivo,
    string UsuarioNome,
    DateTime Em);

public sealed class FiltroHistoricoRequest : ParametrosListagem;

public interface IProvaService
{
    Task<ProvaResponse> ObterAsync(Guid simuladoId, CancellationToken ct);

    Task<ProvaResponse> SalvarAsync(Guid simuladoId, SalvarProvaRequest request, CancellationToken ct);

    Task<QuestaoAlteradaResponse> AtualizarQuestaoAsync(
        Guid simuladoId, int numero, AtualizarQuestaoRequest request, CancellationToken ct);

    Task<ResultadoPaginado<HistoricoResponse>> HistoricoAsync(
        Guid simuladoId, FiltroHistoricoRequest filtro, CancellationToken ct);
}
