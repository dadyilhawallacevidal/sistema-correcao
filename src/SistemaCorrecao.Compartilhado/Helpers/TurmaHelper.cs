namespace SistemaCorrecao.Compartilhado.Helpers;

public static class TurmaHelper
{
    /// <summary>Como a turma aparece em telas, cartões e listas.</summary>
    public static string Rotulo(string serie, string nome) => $"{serie} {nome}";
}
