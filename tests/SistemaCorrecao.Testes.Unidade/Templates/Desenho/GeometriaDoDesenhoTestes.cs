using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class GeometriaDoDesenhoTestes
{
    private static readonly PerfilDeVersao Perfil = PerfilDeVersao.PerfilEfetivo("1.2", null, 10);

    [Fact]
    public void Grade_com_ultima_coluna_incompleta_numera_coluna_a_coluna()
    {
        var grade = DesenhosDeTeste.Grade(colunas: 3, porColuna: 10) with { Quantidade = 23 };

        var geometria = GeometriaDoDesenho.Bolhas(DesenhosDeTeste.Documento(grade), Perfil);

        Assert.Equal(Enumerable.Range(1, 23), geometria.Questoes.Select(q => q.Numero));
        var onze = geometria.Questoes[10];
        Assert.Equal([1200, 1290, 1380, 1470], onze.Alternativas.Select(a => (int)a.X));
        Assert.All(onze.Alternativas, a => Assert.Equal((1600.0, 23.0), (a.Y, a.Raio)));
        var ultima = geometria.Questoes[^1];
        Assert.Equal((2000.0, 1600 + (2 * 90.0)), (ultima.Alternativas[0].X, ultima.Alternativas[0].Y));
    }

    [Fact]
    public void Duas_grades_em_sequencia_vao_ordenadas_pelo_numero()
    {
        var segunda = DesenhosDeTeste.Grade("g2", x: 400, y: 2600, colunas: 1, porColuna: 5, primeira: 11);
        var primeira = DesenhosDeTeste.Grade(colunas: 1, porColuna: 10);

        var geometria = GeometriaDoDesenho.Bolhas(DesenhosDeTeste.Documento(segunda, primeira), Perfil);

        Assert.Equal(Enumerable.Range(1, 15), geometria.Questoes.Select(q => q.Numero));
        Assert.Equal(1600, geometria.Questoes[0].Alternativas[0].Y);
        Assert.Equal(2600, geometria.Questoes[10].Alternativas[0].Y);
    }

    [Fact]
    public void Dois_quadros_de_flags_vao_de_cima_para_baixo()
    {
        var baixo = DesenhosDeTeste.Flags("f2", x: 900, y: 1200, nomes: ["abandono", "transferido"]);
        var cima = DesenhosDeTeste.Flags("f1", x: 400, y: 900, nomes: ["ausente", "deficiente"]);

        var geometria = GeometriaDoDesenho.Bolhas(DesenhosDeTeste.Documento(baixo, cima), Perfil);

        Assert.Equal(DesenhosDeTeste.NomesDasFlags, geometria.Flags.Select(f => f.Nome));
        Assert.Equal(
            [(400.0, 900.0), (400.0, 990.0), (900.0, 1200.0), (900.0, 1290.0)],
            geometria.Flags.Select(f => (f.Bolha.X, f.Bolha.Y)));
    }

    [Theory]
    [InlineData("1.2", 10, 5)]
    [InlineData("1.3", 12, 6)]
    public void Codigo_usa_o_numero_por_linha_do_perfil(string versao, int quantidade, int porLinha)
    {
        var perfil = PerfilDeVersao.PerfilEfetivo(versao, null, quantidade);

        var geometria = GeometriaDoDesenho.Bolhas(DesenhosDeTeste.Documento(DesenhosDeTeste.Codigo()), perfil);

        Assert.Equal(perfil.LetrasCodigo, string.Concat(geometria.Codigo.Select(c => c.Letra)));
        var primeiraDaSegundaLinha = geometria.Codigo[porLinha].Bolha;
        Assert.Equal((1400.0, 1035.0), (primeiraDaSegundaLinha.X, primeiraDaSegundaLinha.Y));
        Assert.Equal((1400 + ((porLinha - 1) * 90.0), 945.0), (geometria.Codigo[porLinha - 1].Bolha.X, geometria.Codigo[porLinha - 1].Bolha.Y));
    }

    [Fact]
    public void Qr_e_posicoes_saem_dos_elementos()
    {
        var documento = DesenhosDeTeste.Padrao();

        var geometria = GeometriaDoDesenho.Bolhas(documento, Perfil);
        var posicoes = GeometriaDoDesenho.Posicoes(documento);

        Assert.Equal(new Area(100, 100, 540, 540), geometria.Qr);
        Assert.Equal(
            [CampoDoCartao.Qr, CampoDoCartao.Nome, CampoDoCartao.Matricula, CampoDoCartao.Turma, CampoDoCartao.Unidade],
            posicoes.Select(p => p.Campo));
        Assert.Equal(new Posicao(CampoDoCartao.Qr, new Area(100, 100, 540, 540), null), posicoes[0]);
        Assert.Equal(new Posicao(CampoDoCartao.Matricula, new Area(700, 270, 700, 60), 11), posicoes[2]);
    }

    [Fact]
    public void Resumo_conta_as_bolhas_do_desenho()
    {
        var geometria = GeometriaDoDesenho.Bolhas(DesenhosDeTeste.Padrao(DesenhosDeTeste.Codigo()), Perfil);

        var resumo = geometria.Resumo(2480, 3508);

        Assert.Equal(
            (2480, 3508, 20, 4, 4, 10, 0),
            (resumo.Largura, resumo.Altura, resumo.QtdQuestoes, resumo.QtdAlternativas, resumo.QtdFlags,
                resumo.QtdCodigoDeficiencia, resumo.CirculosIgnorados));
        Assert.Equal(20 * 4 + 4 + 10, geometria.Circulos().Count());
    }

    [Theory]
    [InlineData(10, 20, 4)]
    [InlineData(3, 7, 1)]
    [InlineData(3, 6, 3)]
    public void Minimo_de_linhas_por_coluna_e_o_da_coluna_mais_curta_ate_quatro(int porColuna, int quantidade, int esperado)
    {
        var grade = DesenhosDeTeste.Grade(colunas: (quantidade + porColuna - 1) / porColuna, porColuna: porColuna) with
        {
            Quantidade = quantidade,
        };

        Assert.Equal(esperado, GeometriaDoDesenho.MinimoLinhasPorColuna(DesenhosDeTeste.Documento(grade)));
    }
}
