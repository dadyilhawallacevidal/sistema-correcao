using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Contracts;

public sealed class FiltroDeCartoesRequest : ParametrosListagem
{
    public Guid? LoteId { get; set; }

    public Guid? SimuladoId { get; set; }

    public Guid? UnidadeId { get; set; }

    public Guid? TurmaId { get; set; }

    public EstadoCartao? Estado { get; set; }
}

public sealed record CartaoItem(
    Guid Id,
    long Numero,
    EstadoCartao Estado,
    string LoteCodigo,
    int Pagina,
    string? AlunoNome,
    string? Matricula,
    string? TurmaNome,
    IReadOnlyList<int> QuestoesPendentes,
    IReadOnlyList<string> FlagsPendentes);

/// <summary>Retângulo em pixels da imagem alinhada.</summary>
public sealed record Regiao(int X, int Y, int Largura, int Altura);

public sealed record SimuladoDoCartao(Guid Id, string Nome);

public sealed record AlunoDoCartao(Guid Id, string Nome, string Matricula);

public sealed record DadosDaLeitura(
    decimal Confianca,
    decimal ConfiancaAlinhamento,
    int VersaoLayout,
    int VersaoCalibracao,
    string VersaoMotor,
    IReadOnlyList<string> Avisos);

public sealed record Sugestao(TipoResposta Resposta, char? Letra);

public sealed record MarcaDaBolha(
    char Letra,
    decimal Preenchimento,
    bool Marcada,
    bool Duvidosa,
    bool Rasura,
    bool ForaDaBolha,
    Regiao? Regiao);

public sealed record QuestaoDoCartao(
    int Numero,
    ClassificacaoLida Classificacao,
    bool Pendente,
    TipoResposta Resposta,
    char? Letra,
    Sugestao Sugestao,
    IReadOnlyList<MarcaDaBolha> Marcas,
    Regiao? Regiao);

public sealed record FlagDoCartao(string Nome, bool? Marcada, bool Pendente, decimal? Preenchimento);

/// <summary>Nunca leva o gabarito.</summary>
public sealed record CartaoDetalhe(
    Guid Id,
    long Numero,
    int Versao,
    EstadoCartao Estado,
    SimuladoDoCartao? Simulado,
    AlunoDoCartao? Aluno,
    bool QrLido,
    DadosDaLeitura? Leitura,
    IReadOnlyList<QuestaoDoCartao> Questoes,
    IReadOnlyList<FlagDoCartao> Flags,
    AlertaItem? Alerta);

public enum TipoDeImagem
{
    Alinhada,
    Original,
}
