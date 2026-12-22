using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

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
