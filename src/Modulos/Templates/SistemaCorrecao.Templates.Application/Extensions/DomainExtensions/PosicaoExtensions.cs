using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;

public static class PosicaoExtensions
{
    /// <summary>O QR não tem fonte; nos demais, ausente vale a fonte padrão.</summary>
    public static Posicao ToDomain(this PosicaoRequest r)
        => new(
            r.Campo!.Value,
            new Area(r.X!.Value, r.Y!.Value, r.Largura!.Value, r.Altura!.Value),
            r.Campo == CampoDoCartao.Qr ? null : r.TamanhoFonte ?? RegrasPosicao.FonteDoTexto);

    public static PosicaoResponse ToResponse(this Posicao p)
        => new(p.Campo, p.Area.X, p.Area.Y, p.Area.Largura, p.Area.Altura, p.TamanhoFonte);

    /// <summary>Na porta a fonte é obrigatória; o QR, que não a tem, leva 0.</summary>
    public static PosicaoRef ToRef(this Posicao p)
        => new(p.Campo, p.Area.X, p.Area.Y, p.Area.Largura, p.Area.Altura, p.TamanhoFonte ?? 0);
}
