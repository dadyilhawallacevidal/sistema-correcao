using System.Text;
using SistemaCorrecao.Compartilhado.Csv;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Compartilhado;

public class CsvEscritorTestes
{
    private static string Texto(CsvEscritor csv) => Encoding.UTF8.GetString(csv.ParaBytes());

    [Fact]
    public void ParaBytes_DeveComecarComBom_ESepararPorPontoEVirgula()
    {
        var csv = new CsvEscritor().Linha("matricula", "nota").Linha("2019004471", 6.82m, 29, null, new DateOnly(2027, 3, 9));

        Assert.Equal(Encoding.UTF8.Preamble.ToArray(), csv.ParaBytes()[..3]);
        Assert.EndsWith("matricula;nota\r\n2019004471;6,82;29;;09/03/2027\r\n", Texto(csv));
    }

    [Theory]
    [InlineData("=SOMA(A1)", "'=SOMA(A1)")]
    [InlineData("+1", "'+1")]
    [InlineData("-cmd", "'-cmd")]
    [InlineData("@x", "'@x")]
    [InlineData("a;b", "\"a;b\"")]
    [InlineData("diz \"oi\"", "\"diz \"\"oi\"\"\"")]
    [InlineData("Ana", "Ana")]
    public void Linha_DeveNeutralizarFormulaECitarSeparador(string valor, string esperado)
        => Assert.EndsWith($"{esperado}\r\n", Texto(new CsvEscritor().Linha(valor)));

    [Fact]
    public void Linha_ComNumeroNegativo_NaoDeveNeutralizar()
        => Assert.EndsWith("-1,5;-2\r\n", Texto(new CsvEscritor().Linha(-1.5m, -2)));
}
