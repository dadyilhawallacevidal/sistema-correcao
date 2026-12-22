using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Domain;

/// <summary>Contagem de uma classe em uma questão, somando os alunos consultados.</summary>
public sealed record ContagemPorQuestao(int Numero, ClasseQuestao Classe, int Quantidade);

/// <summary>Resposta usada no cálculo, para as colunas <c>qNN</c> das exportações.</summary>
public sealed record RespostaGravada(long AlunoId, int Numero, TipoResposta Tipo, char? Letra);

/// <summary>Tudo no cliente ativo (filtro global); o escopo de unidade é de quem chama.</summary>
public interface IResultadoRepositorio
{
    /// <summary>Resultados do simulado com as disciplinas, sem as questões.</summary>
    Task<IReadOnlyList<Resultado>> ListarAsync(long simuladoId, CancellationToken ct);

    /// <summary>Resultado do aluno com questões e disciplinas.</summary>
    Task<Resultado?> ObterAsync(long simuladoId, long alunoId, CancellationToken ct);

    Task<IReadOnlyList<ContagemPorQuestao>> ContarPorQuestaoAsync(
        long simuladoId, IReadOnlyCollection<long> alunoIds, CancellationToken ct);

    Task<IReadOnlyList<RespostaGravada>> ListarRespostasAsync(
        long simuladoId, IReadOnlyCollection<long> alunoIds, CancellationToken ct);

    /// <summary>Trava o simulado até o fim da transação: dois recálculos dele não se atropelam.</summary>
    Task BloquearSimuladoAsync(long simuladoId, CancellationToken ct);

    /// <summary>Apaga na hora os resultados do simulado, ou só o do aluno.</summary>
    Task RemoverAsync(long simuladoId, long? alunoId, CancellationToken ct);

    void Adicionar(Resultado resultado);
}

public interface IPedidoDeCorrecaoRepositorio
{
    /// <summary>Registra um pedido (atômico, grava na hora).</summary>
    Task RegistrarAsync(long simuladoId, long alunoId, CancellationToken ct);

    /// <summary>Pedidos do alvo; do simulado inteiro (<paramref name="alunoId"/> nulo), todos.</summary>
    Task<IReadOnlyList<PedidoLido>> LerAsync(long simuladoId, long? alunoId, CancellationToken ct);

    /// <summary>Iguala a versão atendida à versão lida (um pedido posterior continua pendente).</summary>
    Task MarcarAtendidosAsync(IReadOnlyCollection<PedidoLido> pedidos, CancellationToken ct);

    Task<bool> HaPendenteAsync(long simuladoId, CancellationToken ct);
}
