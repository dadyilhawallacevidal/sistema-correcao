using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Contracts;

public sealed class FiltroDeRevisaoRequest
{
    public Guid? SimuladoId { get; set; }

    public Guid? UnidadeId { get; set; }

    public Guid? TurmaId { get; set; }

    public Guid? LoteId { get; set; }

    public long? DepoisDe { get; set; }
}

public sealed record ProximoDaRevisao(Guid CartaoId, long Numero, int Restantes);

public sealed record DecisaoRequest(AcaoDecisao? Acao, string? Letra, int? Versao);

public sealed record DecisaoResposta(
    int Numero,
    TipoResposta Resposta,
    char? Letra,
    OrigemDaResposta Origem,
    int Versao,
    IReadOnlyList<int> QuestoesPendentes,
    Guid? JobId);

public sealed record FlagsRequest(IReadOnlyDictionary<string, bool>? Flags, int? Versao);

public sealed record FlagDecidida(string Nome, bool? Marcada);

public sealed record FlagsResposta(IReadOnlyList<FlagDecidida> Flags, int Versao, Guid? JobId);

public sealed record VersaoRequest(int? Versao);

/// <summary>Resposta das ações que enfileiram um job.</summary>
public sealed record CartaoAceito(EstadoCartao Estado, int Versao, Guid? JobId);

public sealed record IdentificarRequest(Guid? SimuladoId, Guid? AlunoId, int? Versao);

public sealed record DescartarRequest(string? Motivo, int? Versao);

public sealed record CartaoDescartado(EstadoCartao Estado, int Versao);

public sealed record TornarValidoResposta(EstadoCartao Estado, int Versao, Guid? Substituido, Guid? JobId);

public sealed record ReprocessarCartaoRequest(string? Motivo);

public sealed record CartaoReprocessado(EstadoCartao Estado, Guid JobId);
