using SistemaCorrecao.Cadastros.Application.Portas;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Cadastros.Application.Factories;

public static class TurmaFactory
{
    public static Turma Create(long tenantId, int codigo, long unidadeId, SalvarTurmaRequest request)
    {
        var turma = new Turma(
            tenantId, codigo, unidadeId, request.AnoLetivo!.Value, request.Serie!, request.Nome!, request.Turno!.Value);
        if (request.Ativo == false)
        {
            turma.Desativar(temAlunoAtivo: false);
        }

        return turma;
    }
}

public static class AlunoFactory
{
    public static Aluno Create(long tenantId, long turmaId, SalvarAlunoRequest request)
    {
        var aluno = new Aluno(
            tenantId, request.Matricula!, request.Nome!, request.DataNascimento, turmaId,
            request.Situacao ?? SituacaoAluno.Ativo);
        if (request.Ativo == false)
        {
            aluno.Desativar();
        }

        return aluno;
    }

    /// <summary>Aluno novo vindo de uma linha conferida da planilha.</summary>
    public static Aluno Create(long tenantId, ImportacaoLinha linha)
        => new(
            tenantId, linha.Matricula!, linha.Nome!, linha.DataNascimento, linha.TurmaId!.Value,
            AnaliseDeImportacao.Situacao(linha.SituacaoTexto) ?? SituacaoAluno.Ativo);
}

public static class ImportacaoFactory
{
    private const int Amostras = 2;

    public static ImportacaoAlunos Create(
        long tenantId, string nomeArquivo, int anoLetivo, long? unidadeId, Planilha planilha)
        => new(tenantId, nomeArquivo, anoLetivo, unidadeId, planilha.Linhas.Count);

    public static IReadOnlyList<ImportacaoColuna> Colunas(long tenantId, long importacaoId, Planilha planilha)
        =>
        [
            .. planilha.Colunas.Select((nome, posicao) =>
            {
                var amostras = planilha.Linhas
                    .Select(l => l.Valores[posicao])
                    .Where(v => v is not null)
                    .Take(Amostras)
                    .ToList();
                return new ImportacaoColuna(
                    tenantId, importacaoId, posicao, nome, amostras.ElementAtOrDefault(0), amostras.ElementAtOrDefault(1));
            }),
        ];

    public static IReadOnlyList<ImportacaoMapeamento> Mapeamento(
        long tenantId, long importacaoId, IReadOnlyDictionary<CampoImportacao, string> mapeamento)
        => [.. mapeamento.Select(par => new ImportacaoMapeamento(tenantId, importacaoId, par.Key, par.Value))];

    public static IReadOnlyList<ImportacaoLinha> Linhas(
        long tenantId, long importacaoId, IEnumerable<LinhaAnalisada> analises)
        => [.. analises.Select(a => new ImportacaoLinha(tenantId, importacaoId, a))];
}
