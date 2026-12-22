using OmrEngine.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Leitura.Application.Helpers;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;

public static class LeituraExtensions
{
    public static ContadoresDoLote ToContadores(this IReadOnlyDictionary<EstadoCartao, int> c) => new(
        c.GetValueOrDefault(EstadoCartao.Recebido),
        c.GetValueOrDefault(EstadoCartao.Processando),
        c.GetValueOrDefault(EstadoCartao.Lido),
        c.GetValueOrDefault(EstadoCartao.RequerRevisao),
        c.GetValueOrDefault(EstadoCartao.Revisado),
        c.GetValueOrDefault(EstadoCartao.NaoIdentificado),
        c.GetValueOrDefault(EstadoCartao.Duplicado),
        c.GetValueOrDefault(EstadoCartao.Erro),
        c.GetValueOrDefault(EstadoCartao.Descartado));

    public static ArquivoDoLote ToResponse(this LoteArquivo a) => new(a.NomeArquivo, a.Aceito, a.Paginas, a.MotivoRecusa);

    public static LoteItem ToItem(
        this Lote lote,
        EstadoLote estado,
        IReadOnlyDictionary<EstadoCartao, int> contadores,
        string? simuladoNome,
        string enviadoPor) => new(
        lote.PublicId,
        lote.Codigo,
        estado,
        simuladoNome,
        enviadoPor,
        lote.CriadoEm,
        lote.TotalPaginas,
        contadores.ToContadores());

    public static LoteDetalhe ToDetalhe(
        this Lote lote,
        EstadoLote estado,
        IReadOnlyDictionary<EstadoCartao, int> contadores,
        IEnumerable<LoteArquivo> arquivos,
        string? simuladoNome,
        string enviadoPor) => new(
        lote.PublicId,
        lote.Codigo,
        estado,
        lote.TotalPaginas,
        lote.JobId,
        contadores.ToContadores(),
        [.. arquivos.Select(a => a.ToResponse())],
        simuladoNome,
        enviadoPor,
        lote.CriadoEm);

    public static CartaoItem ToItem(
        this Cartao cartao,
        string loteCodigo,
        AlunoRef? aluno,
        TurmaRef? turma,
        IEnumerable<CartaoResposta> respostas,
        IEnumerable<CartaoFlag> flags) => new(
        cartao.PublicId,
        cartao.Numero,
        cartao.Estado,
        loteCodigo,
        cartao.Pagina,
        aluno?.Nome,
        aluno?.Matricula,
        turma is null ? null : TurmaHelper.Rotulo(turma.Serie, turma.Nome).Trim(),
        respostas.QuestoesPendentes(),
        [.. flags.Where(f => f.Marcada is null).Select(f => f.Nome).Order(StringComparer.Ordinal)]);

    public static IReadOnlyList<int> QuestoesPendentes(this IEnumerable<CartaoResposta> respostas)
        => [.. respostas.Where(r => r.Resposta == TipoResposta.Pendente).Select(r => r.Numero).Order()];

    public static bool TemPendencia(this IEnumerable<CartaoResposta> respostas, IEnumerable<CartaoFlag> flags)
        => respostas.Any(r => r.Resposta == TipoResposta.Pendente) || flags.Any(f => f.Marcada is null);

    public static MarcaDaQuestao ToRegra(this MarcaLida m) => new(m.Letra, m.Marcada, m.Duvidosa, m.Rasura);

    public static MarcaDaBolha ToResponse(this MarcaLida m, BolhaLayout? bolha) => new(
        m.Letra,
        m.Preenchimento,
        m.Marcada,
        m.Duvidosa,
        m.Rasura,
        m.ForaDaBolha,
        bolha is null ? null : GeometriaHelper.DaBolha(bolha));

    /// <summary>Questão da leitura com a resposta efetiva e a posição no layout.</summary>
    public static QuestaoDoCartao ToResponse(
        this QuestaoLida questao, CartaoResposta? efetiva, IReadOnlyList<MarcaLida> marcas, QuestaoLayout? layout)
    {
        var (resposta, letra) = RegrasDeLeitura.Sugestao(marcas.Select(m => m.ToRegra()));
        return new QuestaoDoCartao(
            questao.Numero,
            questao.Classificacao,
            efetiva?.Resposta == TipoResposta.Pendente,
            efetiva?.Resposta ?? TipoResposta.Pendente,
            efetiva?.Letra,
            new Sugestao(resposta, letra),
            [.. marcas.Select(m => m.ToResponse(layout?.Alternativas.FirstOrDefault(b => b.Letra == m.Letra)))],
            layout is null ? null : GeometriaHelper.Envolver([.. layout.Alternativas], 0.5));
    }

    public static AlertaItem ToItem(this Alerta alerta, Cartao cartao, string? unidadeNome, Guid? cartaoValidoId) => new(
        alerta.PublicId,
        alerta.Tipo,
        alerta.Motivo,
        alerta.Situacao,
        cartao.PublicId,
        cartao.Numero,
        alerta.MatriculaLida,
        unidadeNome,
        cartao.Versao,
        cartaoValidoId,
        alerta.CriadoEm);
}
