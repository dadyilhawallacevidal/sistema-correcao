namespace SistemaCorrecao.Resultados.Contracts;

public sealed record DisciplinaResultadoResponse(
    string Disciplina,
    decimal Nota,
    int Acertos,
    int Erros,
    int Brancos,
    int Rasuras,
    int Anuladas,
    decimal Pontos,
    decimal PontosPossiveis);

/// <summary>Linha da listagem (69).</summary>
public sealed record ResultadoAlunoResponse(
    Guid AlunoId,
    string Matricula,
    string Nome,
    string TurmaNome,
    SituacaoResultado Situacao,
    string? Motivo,
    decimal? Nota,
    decimal? NotaMaxima,
    int? Acertos,
    int? Erros,
    int? Brancos,
    int? Rasuras,
    int? Anuladas,
    Guid? CartaoId,
    IReadOnlyList<DisciplinaResultadoResponse> Disciplinas);

public sealed record AlunoDoResultadoResponse(Guid Id, string Nome, string Matricula);

public sealed record QuestaoResultadoResponse(
    int Numero,
    string Disciplina,
    string? Resposta,
    string? Gabarito,
    ClasseQuestao Classe,
    decimal? Peso,
    decimal Pontos,
    bool Revisada);

/// <summary>Detalhe de um aluno (70).</summary>
public sealed record ResultadoDetalheResponse(
    AlunoDoResultadoResponse Aluno,
    string TurmaNome,
    string UnidadeNome,
    SituacaoResultado Situacao,
    string? Motivo,
    decimal? Nota,
    decimal? NotaMaxima,
    int? Acertos,
    int? Erros,
    int? Brancos,
    int? Rasuras,
    int? Anuladas,
    Guid? CartaoId,
    IReadOnlyList<string> Flags,
    IReadOnlyList<DisciplinaResultadoResponse> Disciplinas,
    IReadOnlyList<QuestaoResultadoResponse> Questoes,
    DateTime? CalculadoEm);

public sealed record MediaDisciplinaResponse(string Disciplina, decimal? Media);

public sealed record PendenciasDoResumoResponse(int Revisao, int Alertas, int Erros);

/// <summary>
/// Acerto por questão entre os corrigidos. A anulada conta como acerto (RN-62), então
/// <c>acertos + erros + brancos + rasuras</c> é sempre o total de corrigidos.
/// </summary>
public sealed record QuestaoResumoResponse(
    int Numero,
    string Disciplina,
    string? Gabarito,
    int Acertos,
    int Erros,
    int Brancos,
    int Rasuras,
    decimal? PercentualAcerto,
    bool Anulada);

/// <summary>Resumo do simulado (71).</summary>
public sealed record ResumoSimuladoResponse(
    int Participantes,
    int Corrigidos,
    int NaoCorrigidos,
    int Pendentes,
    int SemCartao,
    int Erros,
    decimal? Media,
    decimal? Menor,
    decimal? Maior,
    decimal? NotaMaxima,
    IReadOnlyList<int> Distribuicao,
    IReadOnlyList<MediaDisciplinaResponse> Disciplinas,
    PendenciasDoResumoResponse Pendencias,
    bool Recalculando,
    IReadOnlyList<QuestaoResumoResponse> Questoes);

/// <summary>Uma turma no resumo por turma (72).</summary>
public sealed record ResumoTurmaResponse(
    Guid TurmaId,
    string Nome,
    string UnidadeNome,
    int Participantes,
    int Corrigidos,
    decimal? Media,
    IReadOnlyList<int> Distribuicao,
    IReadOnlyList<MediaDisciplinaResponse> Disciplinas);

/// <summary>Uma unidade no resumo por unidade (73).</summary>
public sealed record ResumoUnidadeResponse(
    Guid UnidadeId,
    string Nome,
    int Participantes,
    int Corrigidos,
    decimal? Media,
    IReadOnlyList<int> Distribuicao,
    IReadOnlyList<MediaDisciplinaResponse> Disciplinas);

public sealed record ArquivoExportado(byte[] Conteudo, string TipoConteudo, string Nome);
