using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Domain;

/// <summary>Uma questão já corrigida.</summary>
/// <param name="Tipo">Como a resposta foi lida; distingue branco de rasura quando a questão é anulada.</param>
public sealed record QuestaoCorrigida(
    int Numero,
    string Disciplina,
    string? Assunto,
    TipoResposta Tipo,
    char? Resposta,
    char? Gabarito,
    decimal? Peso,
    ClasseQuestao Classe,
    decimal Pontos,
    bool Revisada);

public sealed record DisciplinaCorrigida(
    string Disciplina,
    int Acertos,
    int Erros,
    int Brancos,
    int Rasuras,
    int Anuladas,
    decimal Pontos,
    decimal PontosPossiveis,
    decimal Nota);

/// <summary>Saída do cálculo de um cartão. Fora de <c>Corrigido</c> não há nota, contadores nem questões.</summary>
public sealed record Correcao(
    SituacaoResultado Situacao,
    string? Motivo,
    decimal? Nota,
    decimal? NotaMaxima,
    int? Acertos,
    int? Erros,
    int? Brancos,
    int? Rasuras,
    int? Anuladas,
    IReadOnlyList<QuestaoCorrigida> Questoes,
    IReadOnlyList<DisciplinaCorrigida> Disciplinas)
{
    public static Correcao SemNota(SituacaoResultado situacao, string? motivo)
        => new(situacao, motivo, null, null, null, null, null, null, null, [], []);
}
