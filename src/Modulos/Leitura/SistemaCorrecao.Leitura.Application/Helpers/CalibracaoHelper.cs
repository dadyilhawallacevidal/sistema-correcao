using OmrEngine.Imaging;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Leitura.Application.Helpers;

public static class CalibracaoHelper
{
    /// <summary>Campo nulo na calibração mantém o padrão do motor.</summary>
    public static OpcoesLeitura ParaOpcoes(CalibracaoRef calibracao)
    {
        var opcoes = new OpcoesLeitura();
        opcoes.LimiarMarcada = (double?)calibracao.LimiarMarcada ?? opcoes.LimiarMarcada;
        opcoes.LimiarBranco = (double?)calibracao.LimiarDuvidoso ?? opcoes.LimiarBranco;
        opcoes.RazaoRasura = (double?)calibracao.RazaoRasura ?? opcoes.RazaoRasura;
        opcoes.NivelTintaSolida = calibracao.NivelTintaSolida ?? opcoes.NivelTintaSolida;
        opcoes.DetectarMarcaForaDaBolha = calibracao.DetectarMarcaForaDaBolha ?? opcoes.DetectarMarcaForaDaBolha;
        return opcoes;
    }
}
