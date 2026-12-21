using SistemaCorrecao.Identidade.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Dominio;

public class PoliticaSenhaTestes
{
    [Theory]
    [InlineData("Ab1defghij")]
    [InlineData("S3nha-Forte-2026")]
    public void Validar_SenhaDentroDaPolitica_NaoDeveApontarFalhas(string senha)
        => Assert.Empty(PoliticaSenha.Validar(senha, "a@b.com", "Outra-Senha-1"));

    [Theory]
    [InlineData("Ab1defghi")]
    [InlineData("abcdefghij1")]
    [InlineData("ABCDEFGHIJ1")]
    [InlineData("Abcdefghijk")]
    [InlineData(null)]
    public void Validar_SenhaForaDaPolitica_DeveApontarFalha(string? senha)
        => Assert.NotEmpty(PoliticaSenha.Validar(senha, "a@b.com", null));

    [Fact]
    public void Validar_SenhaLongaDemais_DeveApontarFalha()
        => Assert.NotEmpty(PoliticaSenha.Validar("Aa1" + new string('x', 126), "a@b.com", null));

    [Fact]
    public void Validar_SenhaIgualAoEmailOuAAtual_DeveApontarFalha()
    {
        Assert.NotEmpty(PoliticaSenha.Validar("Fulano1@exemplo.com", "fulano1@exemplo.com", null));
        Assert.NotEmpty(PoliticaSenha.Validar("S3nha-Forte-2026", "a@b.com", "S3nha-Forte-2026"));
    }

    [Fact]
    public void GerarTemporaria_Sempre_DeveAtenderAPoliticaENaoRepetir()
    {
        var senhas = Enumerable.Range(0, 200).Select(_ => PoliticaSenha.GerarTemporaria()).ToList();

        Assert.All(senhas, s => Assert.Empty(PoliticaSenha.Validar(s, "a@b.com", null)));
        Assert.Equal(senhas.Count, senhas.Distinct().Count());
        Assert.All(senhas, s => Assert.Matches(@"^Tmp-[A-Za-z0-9]{4}-[A-Za-z0-9]{4}-[A-Za-z0-9]{4}$", s));
    }
}
