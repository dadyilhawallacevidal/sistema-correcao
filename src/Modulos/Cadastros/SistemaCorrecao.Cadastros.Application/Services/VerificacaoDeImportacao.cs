using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;

namespace SistemaCorrecao.Cadastros.Application.Services;

/// <param name="Motivo">Nulo quando a conferência ainda vale.</param>
/// <param name="Existentes">Alunos com as matrículas das linhas, rastreados (chave sem diferenciar caixa).</param>
public sealed record SituacaoDaConferencia(string? Motivo, IReadOnlyDictionary<string, AlunoComUnidade> Existentes);

/// <summary>A conferência é de um momento: antes de gravar, confere de novo o que pode ter mudado.</summary>
public sealed class VerificacaoDeImportacao(IAlunoRepositorio alunos, ITurmaRepositorio turmas)
{
    public async Task<SituacaoDaConferencia> VerificarAsync(
        ImportacaoAlunos importacao, IReadOnlyCollection<ImportacaoLinha> linhas, CancellationToken ct)
    {
        var encontrados = await alunos.ObterPorMatriculasAsync([.. linhas.Select(l => l.Matricula!)], ct);
        var existentes = encontrados.ToDictionary(a => a.Aluno.Matricula, StringComparer.OrdinalIgnoreCase);
        var abertas = (await turmas.ListarAtivasDoAnoAsync(importacao.AnoLetivo, importacao.UnidadeId, ct))
            .Select(t => t.Id)
            .ToHashSet();

        return new SituacaoDaConferencia(Motivo(importacao, linhas, existentes, abertas), existentes);
    }

    private static string? Motivo(
        ImportacaoAlunos importacao,
        IReadOnlyCollection<ImportacaoLinha> linhas,
        Dictionary<string, AlunoComUnidade> existentes,
        HashSet<long> turmasAbertas)
    {
        foreach (var linha in linhas)
        {
            var existente = existentes.GetValueOrDefault(linha.Matricula!);
            if (linha.Acao == AcaoLinhaImportacao.Incluir && existente is not null)
            {
                return "Há matrículas cadastradas depois da validação.";
            }

            if (linha.Acao == AcaoLinhaImportacao.Atualizar
                && (existente is null
                    || existente.Aluno.Id != linha.AlunoId
                    || (importacao.UnidadeId is { } unidade && existente.UnidadeId != unidade)))
            {
                return "Há alunos alterados depois da validação.";
            }

            if (linha.TurmaId is not { } turma || !turmasAbertas.Contains(turma))
            {
                return "Há turmas alteradas depois da validação.";
            }
        }

        return null;
    }
}
