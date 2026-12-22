namespace SistemaCorrecao.Avaliacoes.Domain;

/// <summary>Conteúdo do QR do cartão por aluno (contrato, 4.1): <c>1;template;unidade;turma;simulado;matricula</c>.</summary>
public static class QrDoCartao
{
    public static string Montar(int codigoQrTemplate, int codigoUnidade, int codigoTurma, int codigoSimulado, string matricula)
        => string.Join(';', 1, codigoQrTemplate, codigoUnidade, codigoTurma, codigoSimulado, matricula);
}
