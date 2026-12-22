using System.Globalization;
using System.Text;

namespace SistemaCorrecao.Compartilhado.Csv;

/// <summary>
/// CSV do contrato do piloto (item 68): UTF-8 com BOM, separador <c>;</c>, decimal com vírgula e textos que
/// começam como fórmula neutralizados com <c>'</c>.
/// </summary>
public sealed class CsvEscritor
{
    public const string TipoConteudo = "text/csv; charset=utf-8";

    private const char Separador = ';';
    private static readonly char[] InicioDeFormula = ['=', '+', '-', '@', '\t', '\r'];
    private static readonly char[] ExigeAspas = [Separador, '"', '\r', '\n'];
    private static readonly CultureInfo Numeros = CriarCultura();

    private readonly StringBuilder _texto = new();

    public CsvEscritor Linha(params IEnumerable<object?> celulas)
    {
        _texto.AppendJoin(Separador, celulas.Select(Formatar)).Append("\r\n");
        return this;
    }

    public byte[] ParaBytes() => [.. Encoding.UTF8.Preamble, .. Encoding.UTF8.GetBytes(_texto.ToString())];

    private static string Formatar(object? valor) => valor switch
    {
        null => string.Empty,
        string texto => Texto(texto),
        decimal numero => numero.ToString(Numeros),
        double numero => numero.ToString(Numeros),
        float numero => numero.ToString(Numeros),
        DateOnly data => data.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture),
        IFormattable formatavel => formatavel.ToString(null, CultureInfo.InvariantCulture),
        _ => Texto(valor.ToString() ?? string.Empty),
    };

    private static string Texto(string texto)
    {
        if (texto.Length > 0 && InicioDeFormula.Contains(texto[0]))
        {
            texto = "'" + texto;
        }

        return texto.IndexOfAny(ExigeAspas) < 0 ? texto : $"\"{texto.Replace("\"", "\"\"")}\"";
    }

    private static CultureInfo CriarCultura()
    {
        var cultura = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        cultura.NumberFormat.NumberDecimalSeparator = ",";
        return CultureInfo.ReadOnly(cultura);
    }
}
