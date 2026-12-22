using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;

public static class TemplateExtensions
{
    public static TemplateResumoResponse ToResumoResponse(this Template t, int? versaoPublicada)
        => new(
            t.PublicId, t.Tipo, t.CodigoQr, t.Nome, t.QtdQuestoes, t.QtdAlternativas, t.VersaoTxt, t.Situacao,
            t.TemMaster, versaoPublicada, t.CriadoEm, t.AtualizadoEm);

    public static TemplateResponse ToResponse(
        this Template t, bool emUso, VersaoLayout? publicado, int calibracaoVersao, IReadOnlyList<Posicao> posicoes)
        => new(
            t.PublicId, t.Tipo, t.CodigoQr, t.Nome, t.QtdQuestoes, t.QtdAlternativas, t.VersaoTxt, t.Situacao,
            t.TemMaster, emUso,
            publicado is null ? null : new LayoutPublicadoResponse(publicado.PublicId, publicado.Versao),
            calibracaoVersao,
            [.. posicoes.Select(p => p.ToResponse())],
            t.CriadoEm, t.AtualizadoEm);

    public static SituacaoTemplateResponse ToSituacaoResponse(this Template t) => new(t.PublicId, t.Situacao);

    public static TemplateRef ToRef(this Template t, long? layoutPublicadoId)
        => new(
            t.Id, t.PublicId, t.Tipo, t.CodigoQr, t.Nome, t.QtdQuestoes, t.QtdAlternativas, t.VersaoTxtEfetiva,
            t.Situacao, t.TemMaster, layoutPublicadoId);
}
