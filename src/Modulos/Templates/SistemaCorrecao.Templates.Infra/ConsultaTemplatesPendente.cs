using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Templates.Infra;

internal sealed class ConsultaTemplatesPendente : IConsultaTemplates
{
    public Task<TemplateRef?> TemplateAsync(Guid publicId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Templates: implementar IConsultaTemplates.TemplateAsync.");

    public Task<TemplateRef?> TemplatePorIdAsync(long id, CancellationToken ct)
        => throw new NotImplementedException("Módulo Templates: implementar IConsultaTemplates.TemplatePorIdAsync.");

    public Task<TemplateRef?> TemplatePorCodigoQrAsync(int codigoQr, CancellationToken ct)
        => throw new NotImplementedException("Módulo Templates: implementar IConsultaTemplates.TemplatePorCodigoQrAsync.");

    public Task<LayoutRef?> LayoutAsync(long layoutId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Templates: implementar IConsultaTemplates.LayoutAsync.");

    public Task<ModeloDeCartao> ModeloDeCartaoAsync(long templateId, long layoutId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Templates: implementar IConsultaTemplates.ModeloDeCartaoAsync.");

    public Task<CalibracaoRef> CalibracaoAtualAsync(long templateId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Templates: implementar IConsultaTemplates.CalibracaoAtualAsync.");
}
