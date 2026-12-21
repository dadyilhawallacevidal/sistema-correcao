using SistemaCorrecao.Tenancy.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Dominio;

public class CorTestes
{
    [Theory]
    [InlineData("#1f3b5a", "#1F3B5A")]
    [InlineData("#ABCDEF", "#ABCDEF")]
    public void Normalizar_ComCorValida_DeveRetornarMaiusculas(string entrada, string esperado)
        => Assert.Equal(esperado, Cor.Normalizar(entrada));

    [Theory]
    [InlineData("1F3B5A")]
    [InlineData("#FFF")]
    [InlineData("#GGGGGG")]
    [InlineData("vermelho")]
    [InlineData("#1F3B5A\n")]
    public void EhValida_ComFormatoInvalido_DeveRetornarFalso(string entrada)
        => Assert.False(Cor.EhValida(entrada));

    [Theory]
    [InlineData("#000000", 21.0)]
    [InlineData("#FFFFFF", 1.0)]
    [InlineData("#767676", 4.54)]
    public void ContrasteComBranco_ComCorConhecida_DeveSeguirFormulaWcag(string cor, double esperado)
        => Assert.Equal(esperado, Cor.ContrasteComBranco(cor), 2);

    [Theory]
    [InlineData("#1F3B5A", true)]
    [InlineData("#767676", true)]
    [InlineData("#777777", false)]
    [InlineData("#F28C28", false)]
    public void ServeComoPrimaria_ConformeContraste_DeveExigirQuatroECinco(string cor, bool esperado)
        => Assert.Equal(esperado, Cor.ServeComoPrimaria(cor));

    [Fact]
    public void Efetivo_ComCorDoClienteNula_DeveHerdarDaEmpresaEDepoisDaPlataforma()
    {
        var tema = Tema.Efetivo(new Tema(null, "#E8731A"), new Tema("#14532D", "#FACC15"));
        var padrao = Tema.Efetivo(null, new Tema(null, null));

        Assert.Equal(new Tema("#14532D", "#E8731A"), tema);
        Assert.Equal(new Tema("#1F3B5A", "#F28C28"), padrao);
    }
}
