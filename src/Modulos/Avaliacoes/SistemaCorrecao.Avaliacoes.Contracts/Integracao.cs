using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Avaliacoes.Contracts;

public sealed record SimuladoRef(
    long Id,
    Guid PublicId,
    int Codigo,
    string Nome,
    int AnoLetivo,
    SituacaoSimulado Situacao,
    bool Ativo)
{
    /// <summary>Unidades das turmas do simulado: quem consulta aplica o escopo de unidade.</summary>
    public IReadOnlyList<long> UnidadeIds { get; init; } = [];
}

public sealed record QuestaoRef(int Numero, char? Gabarito, string Disciplina, string? Assunto, decimal? Peso, bool Anulada);

/// <param name="LayoutId">Versão de layout fixada (RN-34); nula antes do primeiro cartão.</param>
public sealed record ProvaRef(
    long SimuladoId,
    long TemplateId,
    int QtdQuestoes,
    int QtdAlternativas,
    long? LayoutId,
    IReadOnlyList<QuestaoRef> Questoes);

/// <summary>Fotografia do aluno no simulado: turma e unidade da geração dos cartões.</summary>
public sealed record ParticipanteRef(long AlunoId, long TurmaId, long UnidadeId);

/// <summary>O que os outros módulos leem das avaliações, sempre no cliente ativo e sem escopo de unidade.</summary>
public interface IConsultaAvaliacoes
{
    Task<SimuladoRef?> SimuladoAsync(Guid publicId, CancellationToken ct);

    Task<IReadOnlyList<SimuladoRef>> SimuladosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    Task<SimuladoRef?> SimuladoPorCodigoAsync(int codigo, CancellationToken ct);

    Task<ProvaRef?> ProvaAsync(long simuladoId, CancellationToken ct);

    Task<IReadOnlyList<ParticipanteRef>> ParticipantesAsync(long simuladoId, CancellationToken ct);

    /// <summary>O participante de um aluno, sem trazer os demais; nulo se não participa.</summary>
    async Task<ParticipanteRef?> ParticipanteAsync(long simuladoId, long alunoId, CancellationToken ct)
        => (await ParticipantesAsync(simuladoId, ct)).FirstOrDefault(p => p.AlunoId == alunoId);

    /// <summary>Alguma prova usa o template (trava troca de master e de cadastro).</summary>
    Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct);
}

/// <summary>O marcador que uma alteração de gabarito deixa quando o pedido de recálculo não entra na fila.</summary>
public interface IRecalculoPendente
{
    /// <summary>Revisão da prova com recálculo pendente; nulo se não há.</summary>
    Task<int?> LerAsync(long simuladoId, CancellationToken ct);

    /// <summary>Tira o marcador, se a prova não mudou desde a revisão lida.</summary>
    Task ConcluirAsync(long simuladoId, int revisao, CancellationToken ct);
}

/// <summary>O que a leitura grava nas avaliações. Os dois métodos salvam na hora e são idempotentes.</summary>
public interface IParticipacaoAvaliacoes
{
    /// <summary>Fixa o layout da prova se ainda não houver um e devolve o que vale (RN-34).</summary>
    Task<long> FixarLayoutAsync(long simuladoId, long layoutPublicadoId, CancellationToken ct);

    /// <summary>Devolve o participante, incluindo-o com a turma e a unidade informadas se não existir.</summary>
    Task<ParticipanteRef> GarantirParticipanteAsync(long simuladoId, long alunoId, long turmaId, long unidadeId, CancellationToken ct);
}
