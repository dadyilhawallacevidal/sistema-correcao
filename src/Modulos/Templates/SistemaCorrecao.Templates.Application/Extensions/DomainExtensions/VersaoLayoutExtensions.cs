using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;

public static class VersaoLayoutExtensions
{
    public static LayoutResumoResponse ToResumoResponse(this VersaoLayout l)
        => new(
            l.PublicId, l.Versao, l.Situacao.ToString(), l.Origem.ToString(), l.Consistente, l.Motivo, l.CriadoEm,
            l.Bloqueios);

    /// <param name="posicoes">As da versão desenhada; nulo nas demais.</param>
    public static LayoutResponse ToResponse(this VersaoLayout l, Template template, IReadOnlyList<Posicao>? posicoes)
        => new(
            l.PublicId, l.Versao, l.Situacao.ToString(), l.Origem.ToString(), l.Motivo, l.Largura, l.Altura,
            l.QtdQuestoes, l.QtdAlternativas, l.QtdFlags, l.QtdCodigoDeficiencia, l.CirculosIgnorados, l.Consistente,
            l.Divergencias(template), new RegiaoResponse(l.QrX, l.QrY, l.QrLargura, l.QrAltura), l.PublicadoEm,
            [
                .. l.Avisos.Select(a => new AvisoDoLayoutResponse(
                    a.Codigo, a.Mensagem, a.ElementoId, a.X, a.Y,
                    // O alinhamento fraco impede publicar pelo código, mesmo gravado sem a marca.
                    a.Bloqueante || a.Codigo == CodigosDeAviso.AlinhamentoFraco)),
            ],
            l.Importado,
            posicoes is null ? null : [.. posicoes.Select(p => p.ToResponse())]);

    public static PublicacaoResponse ToPublicacaoResponse(this VersaoLayout l)
        => new(l.PublicId, l.Versao, l.Situacao.ToString(), l.PublicadoEm!.Value);

    public static ArquivamentoLayoutResponse ToArquivamentoResponse(this VersaoLayout l)
        => new(l.PublicId, l.Versao, l.Situacao.ToString());

    public static LayoutRef ToRef(this VersaoLayout l, Guid cliente)
        => new(
            l.Id, l.PublicId, l.TemplateId, l.Versao, ChavesDeTemplateHelper.DoMotor(cliente, l.PublicId), l.Largura, l.Altura);
}
