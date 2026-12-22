using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Services;

public sealed class LayoutService(
    AcessoTemplates acesso,
    IVersaoLayoutRepositorio layouts,
    IPosicaoRepositorio posicoes,
    IArmazenamentoArquivos armazenamento,
    IMotorDeLayout motor,
    IFilaJobs fila,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider relogio) : ILayoutService
{
    public async Task<ExtracaoAceitaResponse> ExtrairAsync(
        Guid templateId, ExtrairLayoutRequest request, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        if (!template.TemMaster)
        {
            throw Erro.Validacao("master", "Envie o master antes de extrair.");
        }

        if (await layouts.ExtracaoEmAndamentoAsync(template.Id, ct))
        {
            throw Erro.EstadoInvalido("Já há uma extração em andamento.");
        }

        var qr = request.Parametros?.Qr is { } r
            ? new Area(r.X!.Value, r.Y!.Value, r.Largura!.Value, r.Altura!.Value)
            : RegrasPosicao.QrPadrao;
        if (!qr.Dentro(new Area(0, 0, RegrasTemplate.LarguraNormalizada, template.MasterAltura ?? RegrasTemplate.AlturaPadrao)))
        {
            throw Erro.Validacao("parametros.qr", "A região do QR sai da página.");
        }

        var versao = await layouts.UltimaVersaoAsync(template.Id, ct) + 1;
        var layout = VersaoLayoutFactory.Create(template.Id, versao, request, qr);
        layouts.Adicionar(layout);
        await unidadeDeTrabalho.SalvarAsync(ct);

        var jobId = await EnfileirarAsync(template, layout, request.Parametros, ct);

        return new ExtracaoAceitaResponse(jobId, layout.PublicId, versao);
    }

    public async Task<IReadOnlyList<LayoutResumoResponse>> ListarAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        return [.. (await layouts.ListarAsync(template.Id, ct)).Select(l => l.ToResumoResponse())];
    }

    public async Task<LayoutResponse> ObterAsync(Guid templateId, int versao, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        return (await acesso.ObterLayoutAsync(template, versao, ct)).ToResponse(template);
    }

    public async Task<ArquivoAberto> PreviaAsync(Guid templateId, int versao, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        var layout = await acesso.ObterLayoutAsync(template, versao, ct);
        if (!layout.TemGeometria)
        {
            throw Erro.EstadoInvalido("Este layout não tem pré-visualização.");
        }

        var chave = ChavesDeTemplateHelper.Previa(await acesso.ClienteAsync(ct), template.PublicId, versao);
        if (await armazenamento.AbrirAsync(chave, ct) is { } guardada)
        {
            return guardada;
        }

        await armazenamento.SalvarAsync(chave, await DesenharAsync(template, layout, ct), ct);
        return await armazenamento.AbrirAsync(chave, ct) ?? throw Erro.Interno();
    }

    public async Task<PublicacaoResponse> PublicarAsync(Guid templateId, int versao, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        var layout = await acesso.ObterLayoutAsync(template, versao, ct);
        // Só o rascunho pode ser publicado; nos demais estados quem recusa é o domínio.
        if (layout.Situacao == SituacaoLayout.Rascunho)
        {
            await ExigirPosicoesValidasAsync(template, layout, ct);
        }

        var agora = relogio.GetUtcNow().UtcDateTime;

        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                // A anterior sai primeiro: o índice único não aceita duas publicadas nem por um instante.
                if (await layouts.PublicadaAsync(template.Id, ct) is { } anterior && anterior.Id != layout.Id)
                {
                    anterior.Arquivar();
                    await unidadeDeTrabalho.SalvarAsync(ct);
                }

                layout.Publicar(template, agora, acesso.UsuarioId);
                template.RegistrarPublicacao(agora);
                await unidadeDeTrabalho.SalvarAsync(ct);
                return true;
            },
            ct);
        await acesso.AuditarAsync(
            TiposAuditoria.PublicacaoDeLayout, $"template {template.CodigoQr}: layout {versao}", ct);

        return layout.ToPublicacaoResponse();
    }

    public async Task<ArquivamentoLayoutResponse> ArquivarAsync(Guid templateId, int versao, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        var layout = await acesso.ObterLayoutAsync(template, versao, ct);
        if (layout.Situacao == SituacaoLayout.Publicada && template.Situacao == SituacaoTemplate.Ativo)
        {
            throw Erro.EstadoInvalido("É a única versão publicada de um template ativo.");
        }

        layout.Arquivar();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: layout {versao} arquivado", ct);

        return layout.ToArquivamentoResponse();
    }

    /// <summary>As posições foram conferidas contra o layout de antes: confere de novo contra este.</summary>
    private async Task ExigirPosicoesValidasAsync(Template template, VersaoLayout layout, CancellationToken ct)
    {
        var gravadas = (await posicoes.ListarAsync(template.Id, ct)).Select(p => p.Valor);
        var completas = RegrasPosicao.Completar(gravadas, layout.Qr);
        var geometria = await GeometriaDaPaginaHelper.LerAsync(armazenamento, motor, template, layout, ct);
        var erros = RegrasPosicao.Validar(completas, geometria);
        if (erros.Count == 0)
        {
            return;
        }

        var porCampo = completas
            .Select((posicao, i) => (posicao.Campo, Erro: erros.GetValueOrDefault($"posicoes[{i}]")))
            .Where(p => p.Erro is not null)
            .ToList();
        throw Erro.EstadoInvalido(
            "Há posições inválidas neste layout.",
            string.Join(' ', porCampo.Select(p => $"{p.Campo}: {p.Erro}")),
            porCampo.ToDictionary(p => $"posicoes.{p.Campo}", p => new[] { p.Erro! }));
    }

    /// <summary>Sem job, a versão não pode ficar "Extraindo": travaria as próximas extrações.</summary>
    private async Task<Guid> EnfileirarAsync(
        Template template, VersaoLayout layout, ParametrosExtracaoRequest? parametros, CancellationToken ct)
    {
        try
        {
            return await fila.EnfileirarAsync(
                JobDeExtracaoFactory.Create(template.PublicId, layout.PublicId, parametros), ct);
        }
        catch
        {
            layout.Falhar("Não foi possível enfileirar a extração.");
            await unidadeDeTrabalho.SalvarAsync(CancellationToken.None);
            throw;
        }
    }

    /// <summary>Sobre o master se ele ainda tem a proporção do layout; senão, sobre a referência.</summary>
    private async Task<byte[]> DesenharAsync(Template template, VersaoLayout layout, CancellationToken ct)
    {
        var usarMaster = template.ArquivoMaster is not null
            && ImagemHelper.MesmaProporcao(template.MasterLargura!.Value, template.MasterAltura!.Value, layout.Largura, layout.Altura);
        var imagem = await armazenamento.LerBytesAsync(usarMaster ? template.ArquivoMaster! : layout.ArquivoReferencia!, ct);
        var json = await armazenamento.LerBytesAsync(layout.ArquivoLayout!, ct);
        return imagem is null || json is null
            ? throw Erro.NaoEncontrado()
            : motor.Previa(imagem, System.Text.Encoding.UTF8.GetString(json));
    }
}
