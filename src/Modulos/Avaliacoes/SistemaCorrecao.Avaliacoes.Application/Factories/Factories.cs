using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;

namespace SistemaCorrecao.Avaliacoes.Application.Factories;

public static class SimuladoFactory
{
    public static Simulado Create(long tenantId, int codigo, SalvarSimuladoRequest request) => new(
        tenantId,
        codigo,
        request.Nome!,
        request.AnoLetivo!.Value,
        request.PeriodoInicio!.Value,
        request.PeriodoFim!.Value);
}

public static class ProvaFactory
{
    public static Prova Create(long tenantId, long simuladoId) => new(tenantId, simuladoId);

    /// <summary>A linha do gabarito já normalizada (letra maiúscula, textos sem espaços).</summary>
    public static DadosDaQuestao CreateQuestao(QuestaoRequest request, int qtdAlternativas) => new(
        request.Numero!.Value,
        RegrasGabarito.Letra(request.Gabarito, qtdAlternativas),
        request.Disciplina!.Trim(),
        string.IsNullOrWhiteSpace(request.Assunto) ? null : request.Assunto.Trim(),
        request.Peso,
        request.Anulada ?? false);

    public static ProvaQuestaoHistorico CreateHistorico(
        long tenantId, long provaId, int numero, MudancaDeQuestao mudanca, string motivo, long usuarioId, DateTime em)
        => new(tenantId, provaId, numero, mudanca, motivo, usuarioId, em);
}

public static class ParticipanteFactory
{
    public static SimuladoParticipante Create(long tenantId, long simuladoId, long alunoId, long turmaId, long unidadeId)
        => new(tenantId, simuladoId, alunoId, turmaId, unidadeId);
}

public static class DocumentoFactory
{
    public static Documento Create(long tenantId, long simuladoId, TipoDocumento tipo, long turmaId, long unidadeId)
        => new(tenantId, simuladoId, tipo, turmaId, unidadeId);
}
