using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Tenancy.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Dominio;

public class TenancyTestes
{
    [Theory]
    [InlineData("ab")]
    [InlineData("Com-Maiuscula")]
    [InlineData("com espaco")]
    [InlineData("-inicio")]
    [InlineData("fim-")]
    public void Empresa_ComSlugInvalido_DeveLancarErroNoCampoSlug(string slug)
    {
        var erro = Assert.Throws<ErroAplicacaoException>(() => new Empresa("Empresa X", slug, null, null, Tema.Vazio));

        Assert.Contains("slug", erro.Errors!.Keys);
    }

    [Fact]
    public void Empresa_DadosValidos_DeveNormalizarTextos()
    {
        var empresa = new Empresa("  Empresa X ", "empresa-x", " EducaMais.APP ", "Contato@X.com", new Tema("#14532d", null));

        Assert.Equal("Empresa X", empresa.Nome);
        Assert.Equal("educamais.app", empresa.Dominio);
        Assert.Equal("contato@x.com", empresa.EmailRemetente);
        Assert.Equal("#14532D", empresa.CorPrimaria);
        Assert.True(empresa.Ativo);
    }

    [Fact]
    public void Empresa_ComPrimariaSemContraste_DeveLancarErroNoCampoDoTema()
    {
        var erro = Assert.Throws<ErroAplicacaoException>(
            () => new Empresa("Empresa X", "empresa-x", null, null, new Tema("#FACC15", null)));

        Assert.Contains("tema.corPrimaria", erro.Errors!.Keys);
    }

    [Fact]
    public void Cliente_Desativar_DeveSerIdempotente()
    {
        var cliente = new Cliente(1, "SEMED Manaus", "semed-manaus", null, Tema.Vazio);

        cliente.Desativar();
        cliente.Desativar();

        Assert.False(cliente.Ativo);
    }

    [Theory]
    [InlineData("1234567")]
    [InlineData("123456789")]
    [InlineData("1234567a")]
    public void Unidade_ComInepInvalido_DeveLancarErro(string inep)
    {
        var erro = Assert.Throws<ErroAplicacaoException>(() => new UnidadeEscolar(1, "E.M. Rio Negro", inep, null));

        Assert.Contains("codigoInep", erro.Errors!.Keys);
    }

    [Fact]
    public void Unidade_ComOpcionaisVazios_DeveGravarNulo()
    {
        var unidade = new UnidadeEscolar(1, "E.M. Rio Negro", "  ", "");

        Assert.Null(unidade.CodigoInep);
        Assert.Null(unidade.Distrito);
    }

    [Fact]
    public void Unidade_Atualizar_DeveSubstituirARepresentacaoCompleta()
    {
        var unidade = new UnidadeEscolar(1, "E.M. Rio Negro", "13045702", "Distrito 2");

        unidade.Atualizar("E.M. Solimões", null, null);

        Assert.Equal("E.M. Solimões", unidade.Nome);
        Assert.Null(unidade.CodigoInep);
        Assert.Null(unidade.Distrito);
    }
}
