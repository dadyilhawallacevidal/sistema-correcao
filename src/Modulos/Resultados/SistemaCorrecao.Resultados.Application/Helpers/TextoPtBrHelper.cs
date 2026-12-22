using System.Globalization;

namespace SistemaCorrecao.Resultados.Application.Helpers;

/// <summary>Busca e ordem de nomes feitas em memória (os nomes vêm das portas, não do banco).</summary>
public static class TextoPtBrHelper
{
    private static readonly CompareInfo Comparacao = CultureInfo.GetCultureInfo("pt-BR").CompareInfo;

    public static readonly IComparer<string> Ordem =
        Comparer<string>.Create((a, b) => Comparacao.Compare(a, b, CompareOptions.IgnoreCase));

    /// <summary>Sem termo, tudo casa; com termo, ignora caixa e acento.</summary>
    public static bool Casa(string? termo, params IEnumerable<string> campos)
    {
        var texto = termo?.Trim();
        return string.IsNullOrEmpty(texto)
            || campos.Any(campo => Comparacao.IndexOf(campo, texto, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
    }
}
