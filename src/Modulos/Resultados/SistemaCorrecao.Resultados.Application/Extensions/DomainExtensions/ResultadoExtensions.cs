using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Extensions.DomainExtensions;

public static class ResultadoExtensions
{
    public static DisciplinaResultadoResponse ToResponse(this ResultadoDisciplina d) => new(
        d.Disciplina, d.Nota, d.Acertos, d.Erros, d.Brancos, d.Rasuras, d.Anuladas, d.Pontos, d.PontosPossiveis);

    public static QuestaoResultadoResponse ToResponse(this ResultadoQuestao q) => new(
        q.Numero,
        q.Disciplina,
        q.Resposta?.ToString(),
        q.Gabarito?.ToString(),
        q.Classe,
        q.Peso,
        q.Pontos,
        q.Revisada);

    public static MediaDisciplinaResponse ToResponse(this MediaDeDisciplina d) => new(d.Disciplina, d.Media);

    /// <summary>Disciplinas na ordem em que aparecem na prova (a da gravação).</summary>
    public static IReadOnlyList<DisciplinaResultadoResponse> DisciplinasToResponse(this Resultado? resultado)
        => [.. (resultado?.Disciplinas ?? []).OrderBy(d => d.Id).Select(d => d.ToResponse())];
}
