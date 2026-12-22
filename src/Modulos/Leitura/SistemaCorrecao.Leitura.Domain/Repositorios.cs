using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Leitura.Domain;

/// <param name="UnidadeDoUsuario">Escopo do usuário: só cartões identificados da unidade dele.</param>
/// <param name="Busca">Número do cartão ou um dos alunos encontrados pela busca.</param>
public sealed record FiltroDeCartoes(
    long? LoteId = null,
    long? SimuladoId = null,
    long? UnidadeId = null,
    long? TurmaId = null,
    EstadoCartao? Estado = null,
    long? UnidadeDoUsuario = null,
    BuscaDeCartao? Busca = null);

public sealed record BuscaDeCartao(long? Numero, IReadOnlyCollection<long> AlunoIds);

/// <param name="Usuario">Com escopo de unidade, o lote que ele mesmo enviou continua visível.</param>
public sealed record FiltroDeLotes(
    long? SimuladoId = null,
    EstadoLote? Estado = null,
    DateTime? De = null,
    DateTime? Ate = null,
    long? UnidadeDoUsuario = null,
    long? Usuario = null);

public sealed record ContagemPorEstado(long LoteId, EstadoCartao Estado, int Quantidade);

public sealed record LeituraCompleta(
    LeituraOmr Leitura,
    IReadOnlyList<QuestaoLida> Questoes,
    IReadOnlyList<MarcaLida> Marcas,
    IReadOnlyList<FlagLida> Flags,
    IReadOnlyList<AvisoDeLeitura> Avisos);

public sealed record AlertaDeCartao(Alerta Alerta, Cartao Cartao);

public sealed record FiltroDeAlertas(FiltroDeCartoes Cartoes, TipoAlerta? Tipo, SituacaoAlerta Situacao);

public interface ILoteRepositorio
{
    void Adicionar(Lote lote);

    void Adicionar(LoteArquivo arquivo);

    Task<Lote?> ObterAsync(Guid publicId, long? unidadeDoUsuario, long? usuario, CancellationToken ct);

    Task<Lote?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<IReadOnlyList<Lote>> PorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    Task<Pagina<Lote>> ListarAsync(Consulta consulta, FiltroDeLotes filtro, CancellationToken ct);

    Task<IReadOnlyList<LoteArquivo>> ArquivosAsync(long loteId, CancellationToken ct);

    /// <summary>Lote do simulado, ou sem simulado, que ainda não teve as páginas separadas.</summary>
    Task<bool> HaNaFilaAsync(long simuladoId, CancellationToken ct);

    Task<IReadOnlyList<ContagemPorEstado>> ContarAsync(
        IReadOnlyCollection<long> loteIds, long? unidadeDoUsuario, CancellationToken ct);
}

public interface ICartaoRepositorio
{
    void Adicionar(Cartao cartao);

    void Adicionar(CartaoResposta resposta);

    void Adicionar(CartaoFlag flag);

    void Adicionar(Revisao revisao);

    void Remover(CartaoResposta resposta);

    void Remover(CartaoFlag flag);

    Task<Cartao?> ObterAsync(Guid publicId, long? unidadeDoUsuario, CancellationToken ct);

    Task<IReadOnlyList<Cartao>> PorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    /// <summary>O cartão que vale para o aluno no simulado.</summary>
    Task<Cartao?> ObterValidoAsync(long simuladoId, long alunoId, CancellationToken ct);

    Task<IReadOnlyList<Cartao>> ValidosAsync(long simuladoId, long? alunoId, CancellationToken ct);

    Task<IReadOnlyList<Cartao>> DoLoteAsync(long loteId, CancellationToken ct);

    Task<Pagina<Cartao>> ListarAsync(Consulta consulta, FiltroDeCartoes filtro, CancellationToken ct);

    /// <summary>Menor número acima de <paramref name="depoisDe"/> entre os que casam com o filtro.</summary>
    Task<Cartao?> PrimeiroAsync(FiltroDeCartoes filtro, long depoisDe, CancellationToken ct);

    Task<int> ContarAsync(FiltroDeCartoes filtro, CancellationToken ct);

    /// <summary>Cartão do simulado, ou de simulado ainda desconhecido, esperando leitura.</summary>
    Task<bool> HaAguardandoLeituraAsync(long simuladoId, CancellationToken ct);

    /// <summary>Cartões com leitura, sem os descartados, por simulado.</summary>
    Task<IReadOnlyDictionary<long, int>> ContarLidosAsync(IReadOnlyCollection<long> simuladoIds, long? unidadeDoUsuario, CancellationToken ct);

    Task<IReadOnlyList<CartaoResposta>> RespostasAsync(IReadOnlyCollection<long> cartaoIds, CancellationToken ct);

    Task<IReadOnlyList<CartaoFlag>> FlagsAsync(IReadOnlyCollection<long> cartaoIds, CancellationToken ct);

    /// <summary>Até o fim da transação, ninguém mais decide qual cartão vale para o aluno no simulado.</summary>
    Task BloquearAlunoAsync(long simuladoId, long alunoId, CancellationToken ct);

    /// <summary>Grava a leitura e o que veio com ela; chame dentro de uma transação.</summary>
    Task AdicionarLeituraAsync(LeituraCompleta leitura, CancellationToken ct);

    Task<int> ProximaSequenciaAsync(long cartaoId, CancellationToken ct);

    Task<LeituraCompleta?> LeituraAsync(long leituraId, CancellationToken ct);
}

public interface IAlertaRepositorio
{
    void Adicionar(Alerta alerta);

    Task<Alerta?> AbertoDoCartaoAsync(long cartaoId, CancellationToken ct);

    Task<Pagina<AlertaDeCartao>> ListarAsync(Consulta consulta, FiltroDeAlertas filtro, CancellationToken ct);

    Task<IReadOnlyDictionary<TipoAlerta, int>> ContarAbertosAsync(FiltroDeCartoes filtro, CancellationToken ct);
}

/// <summary>Consultas de apoio ao que é comum (cliente, unidades e usuários).</summary>
public interface IReferenciasDaLeitura
{
    Task<Guid> ClienteAsync(CancellationToken ct);

    Task<long?> UnidadeAsync(Guid publicId, CancellationToken ct);

    Task<IReadOnlyDictionary<long, string>> NomesDeUnidadesAsync(IReadOnlyCollection<long> ids, CancellationToken ct);

    Task<IReadOnlyDictionary<long, string>> NomesDeUsuariosAsync(IReadOnlyCollection<long> ids, CancellationToken ct);
}
