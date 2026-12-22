using System.Globalization;
using System.Text;

namespace SistemaCorrecao.Cadastros.Domain.Helpers;

public static class TextoComparavelHelper
{
    /// <summary>Forma de comparação de um texto digitado: sem acento, sem caixa e com um espaço só entre palavras.</summary>
    public static string Chave(string? texto)
    {
        var decomposto = (texto ?? string.Empty).Normalize(NormalizationForm.FormD);
        var chave = new StringBuilder(decomposto.Length);
        var espaco = false;
        foreach (var letra in decomposto)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letra) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (char.IsWhiteSpace(letra))
            {
                espaco = chave.Length > 0;
                continue;
            }

            if (espaco)
            {
                chave.Append(' ');
                espaco = false;
            }

            chave.Append(char.ToUpperInvariant(letra));
        }

        return chave.ToString();
    }
}
