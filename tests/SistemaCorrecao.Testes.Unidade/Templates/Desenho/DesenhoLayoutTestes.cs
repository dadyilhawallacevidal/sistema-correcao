using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class DesenhoLayoutTestes
{
    private static void Conflito(Action acao)
        => Assert.Equal("conflito", Assert.Throws<ErroAplicacaoException>(acao).Codigo);

    [Fact]
    public void Nasce_vazio_na_revisao_zero()
    {
        var desenho = new DesenhoLayout(5);

        Assert.Equal((5L, 0, 2, false), (desenho.TemplateId, desenho.Revisao, desenho.VersaoEsquema, desenho.Importado));
        Assert.Empty(desenho.Documento.Elementos);
        Assert.Null(desenho.ImportadoDeTemplateId);
    }

    [Fact]
    public void Cada_gravacao_avanca_a_revisao()
    {
        var desenho = new DesenhoLayout(5);

        desenho.Salvar(DesenhosDeTeste.Padrao(), 0);
        desenho.Salvar(DesenhosDeTeste.Documento(), 1);

        Assert.Equal(2, desenho.Revisao);
        Assert.Empty(desenho.Documento.Elementos);
    }

    [Fact]
    public void Salvar_DocumentoNaVersao1_DeveGravarNaVersao2()
    {
        var desenho = new DesenhoLayout(5);

        desenho.Salvar(DesenhosDeTeste.Padrao() with { VersaoEsquema = 1 }, 0);

        Assert.Equal((2, 2), (desenho.VersaoEsquema, desenho.Documento.VersaoEsquema));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void Revisao_diferente_e_conflito_e_nada_muda(int revisao)
    {
        var desenho = new DesenhoLayout(5);
        desenho.Salvar(DesenhosDeTeste.Padrao(), 0);
        var gravado = desenho.Documento;

        Conflito(() => desenho.Salvar(DesenhosDeTeste.Documento(), revisao));
        Conflito(() => desenho.Substituir(DesenhosDeTeste.Documento(), true, 3, revisao));

        Assert.Same(gravado, desenho.Documento);
        Assert.Equal((1, false), (desenho.Revisao, desenho.Importado));
    }

    [Fact]
    public void Substituir_marca_a_origem_e_salvar_depois_a_mantem()
    {
        var desenho = new DesenhoLayout(5);

        desenho.Substituir(DesenhosDeTeste.Padrao(), importado: true, importadoDeTemplateId: 9, revisaoEsperada: 0);
        desenho.Salvar(DesenhosDeTeste.Padrao(), 1);

        Assert.Equal((2, true, 9L), (desenho.Revisao, desenho.Importado, desenho.ImportadoDeTemplateId));
        desenho.Substituir(DesenhosDeTeste.Padrao(), importado: false, importadoDeTemplateId: 8, revisaoEsperada: 2);
        Assert.Equal((false, 8L), (desenho.Importado, desenho.ImportadoDeTemplateId));
    }
}
