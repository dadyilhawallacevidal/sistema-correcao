using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>O master é o do layout? Decidido pelas bolhas detectadas nele (hotfix 0.4.1).</summary>
public sealed class ConferenciaPorDeteccaoTestes
{
    [Fact]
    public void Confere_ComOMasterDoProprioDesenho_DeveAceitarERecusarAGeometriaDeslocada()
    {
        var cartao = CartaoSintetico.Renderizar(DesenhosDeTeste.Padrao(), DesenhosDeTeste.Template());

        var detectados = new MotorDoDesenho().DetectarBolhas(cartao.Master);

        Assert.True(ConferenciaPorDeteccao.Confere(cartao.Geometria, detectados));
        Assert.False(ConferenciaPorDeteccao.Confere(Deslocada(cartao.Geometria, cartao.Geometria.RaioBolha), detectados));
    }

    /// <summary>50 bolhas: o mínimo de 98% deixa faltar uma, não duas.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Confere_ComBolhasAusentes_DeveExigirNoventaEOitoPorCento(int ausentes, bool confere)
    {
        var geometria = Fileira(50);

        var detectados = geometria.Circulos().Skip(ausentes).ToList();

        Assert.Equal(confere, ConferenciaPorDeteccao.Confere(geometria, detectados));
    }

    [Theory]
    [InlineData(10, true)]
    [InlineData(10.1, false)]
    public void Confere_ComCentroDeslocado_DeveTolerarAteMeioRaio(double desvio, bool confere)
    {
        var geometria = Fileira(10);

        var detectados = geometria.Circulos().Select(c => c with { X = c.X + desvio }).ToList();

        Assert.Equal(confere, ConferenciaPorDeteccao.Confere(geometria, detectados));
    }

    [Fact]
    public void Confere_SemBolhasNoLayout_NaoDeveAceitar()
        => Assert.False(ConferenciaPorDeteccao.Confere(Fileira(0), [new Circulo(10, 10, 20)]));

    private static GeometriaGerada Fileira(int bolhas)
        => new(
            20,
            [],
            [.. Enumerable.Range(0, bolhas).Select(i => new FlagGerada($"f{i}", new Circulo(100 + (i * 45), 500, 20)))],
            [],
            new Area(100, 100, 540, 540));

    private static GeometriaGerada Deslocada(GeometriaGerada geometria, double pontos)
    {
        Circulo Mover(Circulo c) => c with { X = c.X + pontos };

        return geometria with
        {
            Questoes = [.. geometria.Questoes.Select(q => q with { Alternativas = [.. q.Alternativas.Select(Mover)] })],
            Flags = [.. geometria.Flags.Select(f => f with { Bolha = Mover(f.Bolha) })],
            Codigo = [.. geometria.Codigo.Select(c => c with { Bolha = Mover(c.Bolha) })],
        };
    }
}
