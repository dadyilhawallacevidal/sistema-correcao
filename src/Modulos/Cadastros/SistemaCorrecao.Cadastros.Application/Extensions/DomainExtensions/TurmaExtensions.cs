using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;

namespace SistemaCorrecao.Cadastros.Application.Extensions.DomainExtensions;

public static class TurmaExtensions
{
    public static TurmaResponse ToResponse(this Turma t, Guid unidadeId, string unidadeNome, int quantidadeAlunos)
        => new(
            t.PublicId, t.Codigo, unidadeId, unidadeNome, t.AnoLetivo, t.Serie, t.Nome, t.Turno, t.Ativo,
            quantidadeAlunos, t.CriadoEm, t.AtualizadoEm);

    public static TurmaResponse ToResponse(this TurmaDetalhe detalhe)
        => detalhe.Turma.ToResponse(detalhe.UnidadePublicId, detalhe.UnidadeNome, detalhe.QuantidadeAlunos);
}
