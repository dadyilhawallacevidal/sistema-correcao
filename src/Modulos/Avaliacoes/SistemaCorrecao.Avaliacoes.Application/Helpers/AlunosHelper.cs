using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Helpers;

public static class AlunosHelper
{
    /// <summary>Alunos que recebem cartão, por turma.</summary>
    public static ILookup<long, AlunoRef> ElegiveisPorTurma(IEnumerable<AlunoRef> alunos)
        => alunos.Where(a => Elegibilidade.RecebeCartao(a.Ativo, a.Situacao)).ToLookup(a => a.TurmaId);
}
