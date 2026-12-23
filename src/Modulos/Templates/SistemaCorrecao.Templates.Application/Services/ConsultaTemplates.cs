using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>A porta que Avaliações, Leitura e Resultados consomem, sempre no cliente ativo.</summary>
public sealed class ConsultaTemplates(
    ITemplateRepositorio templates,
    IVersaoLayoutRepositorio layouts,
    ICalibracaoRepositorio calibracoes,
    IPosicaoRepositorio posicoes,
    IArmazenamentoArquivos armazenamento,
    IClienteAtual clientes) : IConsultaTemplates
{
    public async Task<TemplateRef?> TemplateAsync(Guid publicId, CancellationToken ct)
        => await ReferenciaAsync(await templates.ObterAsync(publicId, ct), ct);

    public async Task<TemplateRef?> TemplatePorIdAsync(long id, CancellationToken ct)
        => await ReferenciaAsync(await templates.ObterPorIdAsync(id, ct), ct);

    public async Task<TemplateRef?> TemplatePorCodigoQrAsync(int codigoQr, CancellationToken ct)
        => await ReferenciaAsync(await templates.ObterPorCodigoQrAsync(codigoQr, ct), ct);

    public async Task<LayoutRef?> LayoutAsync(long layoutId, CancellationToken ct)
        => await layouts.ObterPorIdAsync(layoutId, ct) is { PublicadoEm: not null } layout
            ? layout.ToRef((await clientes.ObterAsync(ct)).PublicId)
            : null;

    public async Task<ModeloDeCartao> ModeloDeCartaoAsync(long templateId, long layoutId, CancellationToken ct)
    {
        var template = await templates.ObterPorIdAsync(templateId, ct) ?? throw Erro.NaoEncontrado();
        var layout = await layouts.ObterPorIdAsync(layoutId, ct);
        if (layout is not { PublicadoEm: not null } || layout.TemplateId != template.Id)
        {
            throw Erro.NaoEncontrado();
        }

        var cliente = (await clientes.ObterAsync(ct)).PublicId;
        // A versão desenhada imprime com o master e as posições guardados nela, seja qual for o master do template.
        if (layout.Origem == OrigemLayout.Desenho)
        {
            var documento = await DesenhoDaVersaoHelper.LerAsync(
                armazenamento, cliente, template.PublicId, layout.Versao, ct)
                ?? throw Erro.EstadoInvalido("A cópia do desenho desta versão não foi encontrada.");
            return new ModeloDeCartao(
                ChavesDeTemplateHelper.MasterDaVersao(cliente, template.PublicId, layout.Versao),
                layout.ToRef(cliente),
                [.. GeometriaDoDesenho.Posicoes(documento).Select(p => p.ToRef())]);
        }

        if (template.ArquivoMaster is not { } master)
        {
            throw Erro.EstadoInvalido("O template não tem master.");
        }

        var gravadas = await posicoes.ListarAsync(template.Id, ct);
        return new ModeloDeCartao(
            master,
            layout.ToRef(cliente),
            [.. RegrasPosicao.Completar(gravadas.Select(p => p.Valor), layout.Qr).Select(p => p.ToRef())]);
    }

    public async Task<CalibracaoRef> CalibracaoAtualAsync(long templateId, CancellationToken ct)
        => (await calibracoes.AtualAsync(templateId, ct)).ToRef();

    private async Task<TemplateRef?> ReferenciaAsync(Template? template, CancellationToken ct)
        => template is null ? null : template.ToRef((await layouts.PublicadaAsync(template.Id, ct))?.Id);
}
