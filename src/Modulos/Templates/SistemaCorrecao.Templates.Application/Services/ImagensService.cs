using Microsoft.Extensions.Logging;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>Enviar, listar, entregar e apagar as imagens de um template.</summary>
public sealed class ImagensService(
    AcessoTemplates acesso,
    IImagemDeTemplateRepositorio imagens,
    IDesenhoLayoutRepositorio desenhos,
    IArmazenamentoArquivos armazenamento,
    ITratadorDeImagem tratador,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TravasPorTemplate travas,
    ILogger<ImagensService> logger) : IImagensDoDesenhoService
{
    private static ReadOnlySpan<byte> AssinaturaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> AssinaturaJpeg => [0xFF, 0xD8, 0xFF];

    public async Task<IReadOnlyList<ImagemDoDesenhoResponse>> ListarAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        var referenciadas = await ReferenciadasAsync(template, ct);

        return [.. (await imagens.ListarAsync(template.Id, ct))
            .Select(i => i.ToResponse(referenciadas.Contains(i.ImagemId)))];
    }

    public async Task<ImagemDoDesenhoResponse> EnviarAsync(Guid templateId, Stream conteudo, CancellationToken ct)
    {
        var template = await ObterParaEscritaAsync(templateId, ct);
        var bytes = await LerAsync(conteudo, ct);
        ExigirPngOuJpeg(bytes);
        // Antes de decodificar, para recusar barato; a contagem que vale é a de dentro da trava.
        await ExigirVagaAsync(template, ct);
        var tratada = tratador.Normalizar(bytes)
            ?? throw Erro.Validacao("arquivo", "A imagem não pôde ser lida ou tem um lado acima de 4000 px.");

        var cliente = await acesso.ClienteAsync(ct);
        var imagem = ImagemDeTemplateFactory.Create(template.Id, Guid.NewGuid(), tratada);
        using (await travas.AguardarAsync(template.Id, ct))
        {
            await ExigirVagaAsync(template, ct);
            try
            {
                await ImagensDoDesenhoHelper.GravarAsync(
                    armazenamento, cliente, template.PublicId, imagem.ImagemId, tratada.Conteudo, ct);
                imagens.Adicionar(imagem);
                // Última chance de desistir: cancelado no meio do commit, o arquivo de uma linha gravada sairia.
                ct.ThrowIfCancellationRequested();
                await unidadeDeTrabalho.SalvarAsync(CancellationToken.None);
            }
            catch
            {
                await ImagensDoDesenhoHelper.ApagarSemFalharAsync(
                    armazenamento, logger, cliente, template.PublicId, [imagem.ImagemId]);
                throw;
            }
        }

        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: imagem enviada", ct);

        return imagem.ToResponse(referenciada: false);
    }

    public async Task<ArquivoAberto> AbrirAsync(Guid templateId, Guid imagemId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        var imagem = await ObterImagemAsync(template, imagemId, ct);
        var chave = ChavesDeTemplateHelper.Imagem(await acesso.ClienteAsync(ct), template.PublicId, imagem.ImagemId);
        return await armazenamento.AbrirAsync(chave, ct) ?? throw Erro.NaoEncontrado();
    }

    public async Task ApagarAsync(Guid templateId, Guid imagemId, CancellationToken ct)
    {
        var template = await ObterParaEscritaAsync(templateId, ct);
        var cliente = await acesso.ClienteAsync(ct);
        // Da conferência ao commit sob a trava: uma gravação de desenho no meio passaria a usar a imagem apagada.
        using (await travas.AguardarAsync(template.Id, ct))
        {
            var imagem = await ObterImagemAsync(template, imagemId, ct);
            if ((await ReferenciadasAsync(template, ct)).Contains(imagemId))
            {
                throw Erro.EstadoInvalido(
                    "A imagem é usada pelo desenho salvo.", "Remova-a do desenho e salve antes de apagar.");
            }

            imagens.Remover(imagem);
            await unidadeDeTrabalho.SalvarAsync(ct);
        }

        // O arquivo só depois do commit: uma linha sem arquivo seria uma imagem quebrada.
        await ImagensDoDesenhoHelper.ApagarSemFalharAsync(armazenamento, logger, cliente, template.PublicId, [imagemId]);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: imagem apagada", ct);
    }

    private async Task ExigirVagaAsync(Template template, CancellationToken ct)
    {
        if ((await imagens.ListarAsync(template.Id, ct)).Count >= ImagemDeTemplate.Maximo)
        {
            throw Erro.LimiteImagens(ImagemDeTemplate.Maximo);
        }
    }

    private async Task<Template> ObterParaEscritaAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        template.ExigirOrigem(OrigemDoMaster.Desenho);
        RegrasDoDesenhoHelper.ExigirDesenhavel(template);
        return template;
    }

    private async Task<ImagemDeTemplate> ObterImagemAsync(Template template, Guid imagemId, CancellationToken ct)
        => await imagens.ObterAsync(template.Id, imagemId, ct) ?? throw Erro.NaoEncontrado();

    private async Task<IReadOnlySet<Guid>> ReferenciadasAsync(Template template, CancellationToken ct)
        => (await desenhos.ObterAsync(template.Id, ct))?.Documento.ImagensReferenciadas().ToHashSet()
            ?? [];

    private static async Task<byte[]> LerAsync(Stream conteudo, CancellationToken ct)
    {
        using var memoria = new MemoryStream();
        await conteudo.CopyToAsync(memoria, ct);
        return memoria.Length > LimitesDeImagem.BytesMaximos
            ? throw Erro.ArquivoGrande($"Arquivo acima do limite de {LimitesDeImagem.BytesMaximos / 1024 / 1024} MB.")
            : memoria.ToArray();
    }

    /// <summary>Pela assinatura, não pelo nome nem pelo tipo declarado.</summary>
    private static void ExigirPngOuJpeg(ReadOnlySpan<byte> bytes)
    {
        if (!bytes.StartsWith(AssinaturaPng) && !bytes.StartsWith(AssinaturaJpeg))
        {
            throw Erro.TipoNaoSuportado("Envie uma imagem PNG ou JPEG.");
        }
    }
}
