using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Avaliacoes.Domain;

/// <param name="UnidadeId">Escopo de unidade: só simulados com turma dela.</param>
public sealed record FiltroDeSimulados(int? AnoLetivo, SituacaoSimulado? Situacao, bool Ativo, long? UnidadeId);

public sealed record ContagemPorTurma(long SimuladoId, long TurmaId, int Quantidade);

public interface ISimuladoRepositorio
{
    /// <summary>Com as turmas, para alteração.</summary>
    Task<Simulado?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Simulado?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<Simulado?> ObterPorCodigoAsync(int codigo, CancellationToken ct);

    Task<IReadOnlyList<Simulado>> ListarPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    Task<Pagina<Simulado>> ListarAsync(Consulta consulta, FiltroDeSimulados filtro, CancellationToken ct);

    void Adicionar(Simulado simulado);
}

public interface IProvaRepositorio
{
    /// <summary>Com as questões, para alteração.</summary>
    Task<Prova?> ObterDoSimuladoAsync(long simuladoId, CancellationToken ct);

    Task<IReadOnlyDictionary<long, int>> QuantidadeDeQuestoesAsync(IReadOnlyCollection<long> simuladoIds, CancellationToken ct);

    /// <summary>Alguma prova de simulado não excluído usa o template.</summary>
    Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct);

    /// <summary>Grava o layout só se a prova ainda não tiver um (atômico) e devolve o que vale.</summary>
    Task<long?> FixarLayoutAsync(long simuladoId, long layoutVersaoId, CancellationToken ct);

    /// <summary>Tira o marcador de recálculo, se a prova não mudou desde a revisão informada.</summary>
    Task ConcluirRecalculoAsync(long simuladoId, int revisao, CancellationToken ct);

    Task<Pagina<ProvaQuestaoHistorico>> ListarHistoricoAsync(long provaId, Consulta consulta, CancellationToken ct);

    void Adicionar(Prova prova);

    void Adicionar(IEnumerable<ProvaQuestaoHistorico> historico);
}

public interface IParticipanteRepositorio
{
    /// <summary>Rastreados, para a geração dos documentos mover ou remover.</summary>
    Task<IReadOnlyList<SimuladoParticipante>> ListarAsync(long simuladoId, CancellationToken ct);

    /// <summary>Só leitura; nulo se o aluno não participa do simulado.</summary>
    Task<SimuladoParticipante?> ObterAsync(long simuladoId, long alunoId, CancellationToken ct);

    Task<IReadOnlyList<ContagemPorTurma>> ContarPorTurmaAsync(
        IReadOnlyCollection<long> simuladoIds, long? unidadeId, CancellationToken ct);

    /// <summary>Devolve o participante; sem ele, grava o informado. Atômico entre leituras paralelas.</summary>
    Task<SimuladoParticipante> ObterOuGravarAsync(SimuladoParticipante novo, CancellationToken ct);

    void Adicionar(SimuladoParticipante participante);

    void Remover(SimuladoParticipante participante);
}

public interface IDocumentoRepositorio
{
    Task<IReadOnlyList<Documento>> ListarAsync(long simuladoId, CancellationToken ct);

    Task<Documento?> ObterAsync(Guid publicId, CancellationToken ct);

    void Adicionar(Documento documento);

    void Remover(Documento documento);
}
