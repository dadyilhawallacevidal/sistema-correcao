using SistemaCorrecao.Avaliacoes.Contracts;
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
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Services;

public sealed class LayoutService(
    AcessoTemplates acesso,
    IVersaoLayoutRepositorio layouts,
    IPosicaoRepositorio posicoes,
    IConsultaAvaliacoes avaliacoes,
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
        template.ExigirOrigem(OrigemDoMaster.Arquivo);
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
        var layout = await acesso.ObterLayoutAsync(template, versao, ct);
        var documento = layout.Origem == OrigemLayout.Desenho ? await DesenhoDaVersaoAsync(template, layout, ct) : null;
        return layout.ToResponse(template, documento is null ? null : GeometriaDoDesenho.Posicoes(documento));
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
        var desenhada = layout.Origem == OrigemLayout.Desenho;
        if (desenhada)
        {
            await ExigirPromocaoDoMasterAsync(template, ct);
        }

        // Só o rascunho pode ser publicado; nos demais estados quem recusa é o domínio.
        IReadOnlyList<Posicao>? doDesenho = null;
        if (layout.Situacao == SituacaoLayout.Rascunho)
        {
            if (desenhada)
            {
                layout.ExigirSemBloqueios();
                doDesenho = await PosicoesDoDesenhoAsync(template, layout, ct);
            }
            else
            {
                await ExigirPosicoesValidasAsync(template, layout, ct);
            }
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

                if (doDesenho is not null)
                {
                    await PromoverAsync(template, layout, doDesenho, ct);
                }

                layout.Publicar(template, agora, acesso.UsuarioId);
                template.RegistrarPublicacao(agora);
                if (doDesenho is not null)
                {
                    foreach (var superada in (await layouts.ListarAsync(template.Id, ct))
                        .Where(l => l.Id != layout.Id && l.SuperadoPeloMaster(template)))
                    {
                        superada.Arquivar();
                    }
                }

                await unidadeDeTrabalho.SalvarAsync(ct);
                return true;
            },
            ct);

        // A auditoria primeiro: a publicação já foi gravada, e apagar as prévias pode falhar.
        await acesso.AuditarAsync(
            TiposAuditoria.PublicacaoDeLayout, $"template {template.CodigoQr}: layout {versao}", ct);
        if (doDesenho is not null)
        {
            await ApagarPreviasAsync(template, ct);
        }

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
        ExigirSemErros(completas, RegrasPosicao.Validar(completas, geometria));
    }

    private static void ExigirSemErros(IReadOnlyList<Posicao> completas, IReadOnlyDictionary<string, string> erros)
    {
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

    /// <summary>Publicar uma versão desenhada troca o master: só com origem "Desenho" e fora de uso.</summary>
    private async Task ExigirPromocaoDoMasterAsync(Template template, CancellationToken ct)
    {
        template.ExigirOrigem(OrigemDoMaster.Desenho);
        if (await avaliacoes.TemplateEmUsoAsync(template.Id, ct))
        {
            throw Erro.EstadoInvalido(
                "Template em uso não troca o master.", "Copie o desenho para um template novo.");
        }
    }

    /// <summary>As posições do desenho fotografado, conferidas contra a geometria da própria versão.</summary>
    private async Task<IReadOnlyList<Posicao>> PosicoesDoDesenhoAsync(
        Template template, VersaoLayout layout, CancellationToken ct)
    {
        var documento = await DesenhoDaVersaoAsync(template, layout, ct)
            ?? throw Erro.EstadoInvalido("A cópia do desenho desta versão não foi encontrada.");

        // Os nomes das flags seguem a versão do txt: o cadastro pode ter mudado sem mudar as quantidades.
        var perfil = template.PerfilEfetivo();
        if (!GeometriaDoDesenho.Bolhas(documento, perfil).Flags.Select(f => f.Nome)
                .SequenceEqual(perfil.Flags, StringComparer.Ordinal))
        {
            throw Erro.EstadoInvalido("O cadastro mudou depois desta geração.", "Renderize o desenho de novo.");
        }

        var posicoesDoDesenho = GeometriaDoDesenho.Posicoes(documento);
        var geometria = await GeometriaDaPaginaHelper.LerAsync(armazenamento, motor, template, layout, ct);
        ExigirSemErros(posicoesDoDesenho, RegrasPosicao.Validar(posicoesDoDesenho, geometria));
        return posicoesDoDesenho;
    }

    /// <summary>O master da versão passa a ser o do template, e as posições do desenho substituem as gravadas.</summary>
    private async Task PromoverAsync(
        Template template, VersaoLayout layout, IReadOnlyList<Posicao> doDesenho, CancellationToken ct)
    {
        var cliente = await acesso.ClienteAsync(ct);
        template.DefinirMaster(
            ChavesDeTemplateHelper.MasterDaVersao(cliente, template.PublicId, layout.Versao),
            layout.Largura, layout.Altura, layout.MasterHash!);

        await PosicoesHelper.SubstituirAsync(posicoes, template.Id, doDesenho, ct);
    }

    /// <summary>As prévias das versões não desenhadas usam o master do template: são refeitas sob demanda.</summary>
    private async Task ApagarPreviasAsync(Template template, CancellationToken ct)
    {
        var cliente = await acesso.ClienteAsync(ct);
        foreach (var layout in (await layouts.ListarAsync(template.Id, ct)).Where(l => l.Origem != OrigemLayout.Desenho))
        {
            await armazenamento.ApagarAsync(
                ChavesDeTemplateHelper.Previa(cliente, template.PublicId, layout.Versao), ct);
        }
    }

    private async Task<DocumentoDesenho?> DesenhoDaVersaoAsync(
        Template template, VersaoLayout layout, CancellationToken ct)
        => await DesenhoDaVersaoHelper.LerAsync(
            armazenamento, await acesso.ClienteAsync(ct), template.PublicId, layout.Versao, ct);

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

    /// <summary>
    /// A versão desenhada, sobre o próprio master; as demais, sobre o master do template de mesma proporção, senão
    /// sobre a referência.
    /// </summary>
    private async Task<byte[]> DesenharAsync(Template template, VersaoLayout layout, CancellationToken ct)
    {
        string origem;
        if (layout.Origem == OrigemLayout.Desenho)
        {
            origem = ChavesDeTemplateHelper.MasterDaVersao(await acesso.ClienteAsync(ct), template.PublicId, layout.Versao);
        }
        else
        {
            var usarMaster = template.ArquivoMaster is not null
                && ImagemHelper.MesmaProporcao(template.MasterLargura!.Value, template.MasterAltura!.Value, layout.Largura, layout.Altura)
                && !await MasterDeOutroDesenhoAsync(template, layout, ct);
            origem = usarMaster ? template.ArquivoMaster! : layout.ArquivoReferencia!;
        }

        var imagem = await armazenamento.LerBytesAsync(origem, ct);
        var json = await armazenamento.LerBytesAsync(layout.ArquivoLayout!, ct);
        return imagem is null || json is null
            ? throw Erro.NaoEncontrado()
            : motor.Previa(imagem, System.Text.Encoding.UTF8.GetString(json));
    }

    /// <summary>
    /// O master do template foi promovido de uma versão desenhada e não é o deste layout: é outro cartão. Um master
    /// enviado como arquivo serve à prévia mesmo sem ser o da extração (ou sem o layout ter vindo de um).
    /// </summary>
    private async Task<bool> MasterDeOutroDesenhoAsync(Template template, VersaoLayout layout, CancellationToken ct)
        => layout.MasterHash != template.MasterHash
            && (await layouts.ListarAsync(template.Id, ct))
                .Any(l => l.Origem == OrigemLayout.Desenho && l.MasterHash == template.MasterHash);
}
