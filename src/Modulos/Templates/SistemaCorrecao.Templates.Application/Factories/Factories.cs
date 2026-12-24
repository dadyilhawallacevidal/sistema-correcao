using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Factories;

public static class TemplateFactory
{
    public static Template Create(SalvarTemplateRequest request)
        => new(
            request.Tipo!.Value,
            request.CodigoQr!.Value,
            request.Nome!,
            request.QtdQuestoes!.Value,
            request.QtdAlternativas!.Value,
            request.VersaoTxt);

    /// <summary>Template de um layout embutido do motor.</summary>
    public static Template Create(LayoutEmbutido embutido)
    {
        var resumo = embutido.Layout.Resumo;
        var tipo = embutido.VersaoTxt switch
        {
            "questionario-1.0" => TipoTemplate.Qse,
            "discursivo-1.0" => TipoTemplate.Discursivo,
            _ => TipoTemplate.Prova,
        };
        var nome = tipo switch
        {
            TipoTemplate.Qse => $"Questionário {embutido.CodigoQr}",
            TipoTemplate.Discursivo => $"Discursiva {embutido.CodigoQr}",
            _ => $"Cartão {embutido.CodigoQr} · {resumo.QtdQuestoes} questões",
        };

        return new Template(tipo, embutido.CodigoQr, nome, resumo.QtdQuestoes, resumo.QtdAlternativas, embutido.VersaoTxt);
    }
}

public static class VersaoLayoutFactory
{
    public static VersaoLayout Create(long templateId, int versao, ExtrairLayoutRequest request, Area qr)
        => VersaoLayout.Extracao(templateId, versao, request.Motivo!, qr);

    /// <summary>Versão gerada a partir do desenho salvo.</summary>
    public static VersaoLayout Create(long templateId, int versao, string motivo, DesenhoLayout desenho)
        => VersaoLayout.Desenho(
            templateId, versao, motivo, GeometriaDoDesenho.RegiaoDoQr(desenho.Documento), desenho.Revisao,
            desenho.Importado);
}

public static class DesenhoLayoutFactory
{
    /// <summary>Desenho ainda não gravado (revisão 0, página em branco).</summary>
    public static DesenhoLayout Create(long templateId) => new(templateId);
}

public static class ImagemDeTemplateFactory
{
    public static ImagemDeTemplate Create(
        long templateId, Guid imagemId, ImagemDoDesenho imagem, bool recuperada = false)
        => new(templateId, imagemId, imagem.Largura, imagem.Altura, imagem.Conteudo.Length, recuperada);
}

public static class CalibracaoTemplateFactory
{
    public static CalibracaoTemplate Create(long templateId, int versao, ValoresCalibracao valores)
        => new(templateId, versao, valores);
}

public static class PosicaoTemplateFactory
{
    public static PosicaoTemplate Create(long templateId, Posicao posicao) => new(templateId, posicao);
}

public static class JobDeExtracaoFactory
{
    public const string Referencia = "Template";

    public static NovoJob<ExtrairLayoutParametros> Create(Guid templateId, Guid layoutId, ParametrosExtracaoRequest? parametros)
        => new(
            TipoJob.ExtrairLayout,
            Referencia,
            templateId,
            new ExtrairLayoutParametros(
                layoutId, parametros?.MinimoAlternativas ?? 0, parametros?.MinimoLinhasPorColuna ?? 0));
}

public static class JobDeRenderizacaoFactory
{
    public static NovoJob<RenderizarDesenhoParametros> Create(Guid templateId, Guid layoutId)
        => new(
            TipoJob.RenderizarDesenho,
            JobDeExtracaoFactory.Referencia,
            templateId,
            new RenderizarDesenhoParametros(layoutId));
}
