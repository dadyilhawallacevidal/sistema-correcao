using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Avaliacoes.Application.Extensions.DomainExtensions;

public static class AvaliacoesExtensions
{
    public static string Rotulo(this TurmaRef turma) => TurmaHelper.Rotulo(turma.Serie, turma.Nome);

    public static TurmaDoSimuladoResponse ToResponse(this TurmaRef turma, int alunos)
        => new(turma.PublicId, turma.Rotulo(), turma.UnidadeNome, alunos);

    public static SimuladoCriadoResponse ToCriadoResponse(this Simulado s)
        => new(s.PublicId, s.Codigo, s.Situacao, false);

    public static QuestaoResponse ToResponse(this ProvaQuestao q)
        => new(q.Numero, q.Gabarito?.ToString(), q.Disciplina, q.Assunto, q.Peso, q.Anulada);

    public static ProvaResponse ToResponse(this Prova prova, TemplateRef template, Guid? layoutVersaoId) => new(
        template.PublicId,
        template.Nome,
        prova.QtdAlternativas,
        prova.QtdQuestoes,
        layoutVersaoId,
        prova.PesoTotal,
        [.. prova.Questoes.OrderBy(q => q.Numero).Select(q => q.ToResponse())]);

    public static HistoricoResponse ToResponse(this ProvaQuestaoHistorico h, string usuarioNome)
        => new(h.Numero, h.Campo.ToString(), h.ValorAnterior, h.ValorNovo, h.Motivo, usuarioNome, h.Em);

    public static DocumentoResponse ToResponse(this Documento d, TurmaRef turma, bool desatualizado) => new(
        d.PublicId,
        d.Tipo.ToString(),
        turma.PublicId,
        turma.Rotulo(),
        turma.UnidadeNome,
        d.Paginas,
        d.TamanhoBytes,
        d.GeradoEm,
        desatualizado);

    public static SimuladoRef ToRef(this Simulado s)
        => new(s.Id, s.PublicId, s.Codigo, s.Nome, s.AnoLetivo, s.Situacao, s.Ativo)
        {
            UnidadeIds = [.. s.Turmas.Select(t => t.UnidadeId).Distinct()],
        };

    public static ProvaRef ToRef(this Prova p) => new(
        p.SimuladoId,
        p.TemplateId,
        p.QtdQuestoes,
        p.QtdAlternativas,
        p.LayoutVersaoId,
        [.. p.Questoes.OrderBy(q => q.Numero)
            .Select(q => new QuestaoRef(q.Numero, q.Gabarito, q.Disciplina, q.Assunto, q.Peso, q.Anulada))]);

    public static ParticipanteRef ToRef(this SimuladoParticipante p) => new(p.AlunoId, p.TurmaId, p.UnidadeId);
}
