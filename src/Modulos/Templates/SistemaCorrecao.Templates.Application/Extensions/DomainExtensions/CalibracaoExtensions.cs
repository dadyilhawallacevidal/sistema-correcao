using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;

public static class CalibracaoExtensions
{
    public static ValoresCalibracao ToDomain(this SalvarCalibracaoRequest r)
        => new(r.LimiarMarcada, r.LimiarDuvidoso, r.RazaoRasura, r.NivelTintaSolida, r.DetectarMarcaForaDaBolha);

    /// <summary>Sem calibração gravada: versão 0 e só os padrões.</summary>
    public static CalibracaoResponse ToResponse(this CalibracaoTemplate? c)
    {
        var v = c?.Valores ?? ValoresCalibracao.Padroes;
        return new CalibracaoResponse(
            c?.Versao ?? 0,
            new CalibracaoValoresResponse(v.LimiarMarcada, v.LimiarBranco, v.RazaoRasura, v.NivelTintaSolida, v.DetectarMarcaForaDaBolha),
            new CalibracaoEfetivaResponse(
                v.LimiarMarcada ?? RegrasCalibracao.LimiarMarcadaPadrao,
                v.LimiarBranco ?? RegrasCalibracao.LimiarDuvidosoPadrao,
                v.RazaoRasura ?? RegrasCalibracao.RazaoRasuraPadrao,
                v.NivelTintaSolida ?? RegrasCalibracao.NivelTintaSolidaPadrao,
                v.DetectarMarcaForaDaBolha ?? RegrasCalibracao.DetectarMarcaPadrao));
    }

    public static CalibracaoRef ToRef(this CalibracaoTemplate? c)
    {
        var v = c?.Valores ?? ValoresCalibracao.Padroes;
        return new CalibracaoRef(
            c?.Id, c?.Versao ?? 0, v.LimiarMarcada, v.LimiarBranco, v.RazaoRasura, v.NivelTintaSolida, v.DetectarMarcaForaDaBolha);
    }
}
