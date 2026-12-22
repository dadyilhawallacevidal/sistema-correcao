using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;

namespace SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;

public static class ImportacaoExtensions
{
    public static ColunaResponse ToResponse(this ImportacaoColuna coluna)
        => new(coluna.Nome, [.. new[] { coluna.Amostra1, coluna.Amostra2 }.OfType<string>()]);

    public static ImportacaoEnviadaResponse ToEnviadaResponse(
        this ImportacaoAlunos i,
        IReadOnlyList<ImportacaoColuna> colunas,
        IReadOnlyDictionary<CampoImportacao, string> sugestao)
        => new(
            i.PublicId, i.Estado, i.NomeArquivo, i.TotalLinhas, [.. colunas.Select(c => c.ToResponse())],
            sugestao.ToDictionary(p => p.Key.ToString(), p => p.Value));

    public static ImportacaoResponse ToResponse(
        this ImportacaoAlunos i,
        IReadOnlyList<ImportacaoColuna> colunas,
        IReadOnlyList<ImportacaoMapeamento> mapeamento)
        => new(
            i.PublicId, i.Estado, i.NomeArquivo, i.AnoLetivo, i.AtualizarExistentes, i.TotalLinhas, i.Prontas,
            i.Avisos, i.Erros, i.Importadas, i.JobId, [.. colunas.Select(c => c.ToResponse())],
            mapeamento.OrderBy(m => m.Campo).ToDictionary(m => m.Campo.ToString(), m => m.Coluna),
            i.CriadoEm, i.AtualizadoEm);

    public static LinhaImportacaoResponse ToResponse(this ImportacaoLinha l)
        => new(
            l.Linha, l.Matricula, l.Nome, l.DataNascimento, l.UnidadeTexto, l.TurmaTexto, l.SerieTexto, l.TurnoTexto,
            l.SituacaoTexto, l.Resultado, l.Acao,
            [.. l.Mensagens.OrderBy(m => m.Id).Select(m => new MensagemResponse(m.Campo, m.Texto))]);
}
