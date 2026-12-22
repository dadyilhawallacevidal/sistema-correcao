using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Factories;

public static class ResultadoFactory
{
    public static Resultado Create(
        long tenantId,
        long simuladoId,
        ParticipanteRef participante,
        CartaoValido cartao,
        Correcao correcao,
        string versaoGabarito,
        DateTime calculadoEm)
        => new(
            tenantId,
            simuladoId,
            participante.AlunoId,
            cartao.Id,
            cartao.PublicId,
            participante.TurmaId,
            participante.UnidadeId,
            correcao,
            versaoGabarito,
            calculadoEm);
}
