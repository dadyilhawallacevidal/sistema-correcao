using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;

public static class AlunoExtensions
{
    public static AlunoResponse ToResponse(this AlunoDetalhe detalhe)
    {
        var a = detalhe.Aluno;
        return new AlunoResponse(
            a.PublicId, a.Matricula, a.Nome, a.DataNascimento, detalhe.Turma.PublicId, detalhe.Turma.Rotulo,
            detalhe.UnidadeNome, a.Situacao, a.Ativo, a.CriadoEm, a.AtualizadoEm);
    }

    /// <summary>Atualização pela planilha: célula vazia ou data ignorada não apaga o que já existe.</summary>
    public static void AtualizarCom(this Aluno aluno, ImportacaoLinha linha)
        => aluno.Atualizar(
            aluno.Matricula,
            linha.Nome!,
            linha.DataNascimento ?? aluno.DataNascimento,
            linha.TurmaId!.Value,
            string.IsNullOrEmpty(linha.SituacaoTexto)
                ? aluno.Situacao
                : AnaliseDeImportacao.Situacao(linha.SituacaoTexto) ?? SituacaoAluno.Ativo);
}
