using OmrEngine.Imaging;
using SistemaCorrecao.Templates.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates;

public sealed class PadroesDoMotorTestes
{
    /// <summary>A tela mostra os padrões do domínio; se o motor mudar os dele, este teste avisa.</summary>
    [Fact]
    public void Padroes_da_calibracao_sao_os_do_motor()
    {
        var motor = new OpcoesLeitura();

        Assert.Equal((double)RegrasCalibracao.LimiarMarcadaPadrao, motor.LimiarMarcada);
        Assert.Equal((double)RegrasCalibracao.LimiarDuvidosoPadrao, motor.LimiarBranco);
        Assert.Equal((double)RegrasCalibracao.RazaoRasuraPadrao, motor.RazaoRasura);
        Assert.Equal(RegrasCalibracao.NivelTintaSolidaPadrao, motor.NivelTintaSolida);
        Assert.Equal(RegrasCalibracao.DetectarMarcaPadrao, motor.DetectarMarcaForaDaBolha);
    }
}
