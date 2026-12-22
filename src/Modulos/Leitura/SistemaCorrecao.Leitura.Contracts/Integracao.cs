using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Leitura.Contracts;

public sealed record RespostaRef(int Numero, TipoResposta Resposta, char? Letra);

/// <param name="Marcada">Nulo = flag pendente de revisão.</param>
public sealed record FlagRef(string Nome, bool? Marcada);

/// <summary>O cartão que vale para o aluno no simulado, com as respostas e flags efetivas (RN-16).</summary>
public sealed record CartaoValido(
    long Id,
    Guid PublicId,
    long AlunoId,
    EstadoCartao Estado,
    IReadOnlyList<RespostaRef> Respostas,
    IReadOnlyList<FlagRef> Flags);

public sealed record PendenciasDeLeitura(int EmRevisao, int AlertasAbertos, int Erros);

/// <summary>O que os outros módulos leem da leitura, sempre no cliente ativo e sem escopo de unidade.</summary>
public interface IConsultaLeitura
{
    Task<PendenciasDeLeitura> PendenciasAsync(long simuladoId, CancellationToken ct);

    /// <summary>Cartões já lidos por simulado; simulado sem cartão pode não vir.</summary>
    Task<IReadOnlyDictionary<long, int>> CartoesLidosAsync(IReadOnlyCollection<long> simuladoIds, CancellationToken ct);

    /// <summary>Cartões válidos do simulado, ou só o do aluno.</summary>
    Task<IReadOnlyList<CartaoValido>> CartoesValidosAsync(long simuladoId, long? alunoId, CancellationToken ct);
}
