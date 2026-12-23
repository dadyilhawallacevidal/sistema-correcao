using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Services;

public sealed class TemplateService(
    AcessoTemplates acesso,
    ITemplateRepositorio templates,
    IVersaoLayoutRepositorio layouts,
    ICalibracaoRepositorio calibracoes,
    IPosicaoRepositorio posicoes,
    IDesenhoLayoutRepositorio desenhos,
    IConsultaAvaliacoes avaliacoes,
    IArmazenamentoArquivos armazenamento,
    IMotorDeLayout motor,
    IUnidadeDeTrabalho unidadeDeTrabalho) : ITemplateService
{
    private const string OrdenacaoPadrao = "codigoQr";

    public async Task<ResultadoPaginado<TemplateResumoResponse>> ListarAsync(
        FiltroTemplatesRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var pagina = await templates.ListarAsync(
            ConsultaHelper.Interpretar(filtro, OrdenacaoPadrao),
            new FiltroDeTemplates(filtro.Tipo, filtro.Situacao, filtro.QtdAlternativas, filtro.QtdQuestoes),
            ct);

        var comDesenho = await desenhos.ComDesenhoAsync([.. pagina.Itens.Select(i => i.Template.Id)], ct);

        return new ResultadoPaginado<TemplateResumoResponse>(
            [.. pagina.Itens.Select(i => i.Template.ToResumoResponse(i.VersaoPublicada, comDesenho.Contains(i.Template.Id)))],
            pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<TemplateResponse> ObterAsync(Guid id, CancellationToken ct)
        => await DetalharAsync(await acesso.ObterAsync(id, ct), ct);

    public async Task<TemplateResponse> CriarAsync(SalvarTemplateRequest request, CancellationToken ct)
    {
        acesso.ExigirEscrita();
        var template = TemplateFactory.Create(request);
        template.ConfigurarCartao(
            Origem(request) ?? OrigemDoMaster.Arquivo, request.QtdFlags, request.QtdCodigoDeficiencia, emUso: false);
        await ExigirCodigoLivreAsync(template.CodigoQr, null, ct);

        templates.Adicionar(template);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.Criacao, $"template {template.CodigoQr}", ct);

        return template.ToResponse(false, null, 0, RegrasPosicao.Padroes(null), temDesenho: false);
    }

    public async Task<TemplateResponse> AtualizarAsync(Guid id, SalvarTemplateRequest request, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(id, ct);
        acesso.ExigirEscrita();
        var emUso = await avaliacoes.TemplateEmUsoAsync(template.Id, ct);

        template.Atualizar(
            request.Tipo!.Value, request.CodigoQr!.Value, request.Nome!, request.QtdQuestoes!.Value,
            request.QtdAlternativas!.Value, request.VersaoTxt, emUso);
        // Origem omitida mantém a atual; o master e o desenho ficam guardados ao trocar.
        template.ConfigurarCartao(
            Origem(request) ?? template.OrigemMaster, request.QtdFlags, request.QtdCodigoDeficiencia, emUso);
        await ExigirCodigoLivreAsync(template.CodigoQr, template.Id, ct);
        foreach (var layout in await layouts.ListarAsync(template.Id, ct))
        {
            if (layout.Situacao == SituacaoLayout.Rascunho)
            {
                layout.Reavaliar(template);
            }
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}", ct);

        return await DetalharAsync(template, ct);
    }

    public async Task<MasterResponse> EnviarMasterAsync(Guid id, Stream conteudo, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(id, ct);
        acesso.ExigirEscrita();
        template.ExigirOrigem(OrigemDoMaster.Arquivo);
        template.ExigirTrocaDeMaster(await avaliacoes.TemplateEmUsoAsync(template.Id, ct));

        using var memoria = new MemoryStream();
        await conteudo.CopyToAsync(memoria, ct);
        var imagem = await ValidarMasterAsync(template, memoria.ToArray(), ct);

        var cliente = await acesso.ClienteAsync(ct);
        var arquivo = await armazenamento.SalvarAsync(ChavesDeTemplateHelper.Master(cliente, template.PublicId), imagem.Png, ct);
        template.DefinirMaster(arquivo.Chave, imagem.Largura, imagem.Altura, arquivo.Sha256);
        var versoes = await layouts.ListarAsync(template.Id, ct);
        var superadas = versoes.Where(l => l.SuperadoPeloMaster(template)).ToList();
        foreach (var layout in superadas)
        {
            layout.Arquivar();
        }

        await unidadeDeTrabalho.SalvarAsync(ct);

        // As prévias guardadas foram desenhadas sobre o master anterior (ou sobre a referência).
        foreach (var layout in versoes)
        {
            await armazenamento.ApagarAsync(ChavesDeTemplateHelper.Previa(cliente, template.PublicId, layout.Versao), ct);
        }

        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: master", ct);
        foreach (var layout in superadas)
        {
            await acesso.AuditarAsync(
                TiposAuditoria.Alteracao,
                $"template {template.CodigoQr}: layout {layout.Versao} arquivado (master trocado)",
                ct);
        }

        return new MasterResponse(true, imagem.Largura, imagem.Altura);
    }

    public async Task<ArquivoAberto> AbrirMasterAsync(Guid id, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(id, ct);
        return template.ArquivoMaster is { } chave && await armazenamento.AbrirAsync(chave, ct) is { } arquivo
            ? arquivo
            : throw Erro.NaoEncontrado();
    }

    public async Task<SituacaoTemplateResponse> AtivarAsync(Guid id, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(id, ct);
        acesso.ExigirEscrita();
        template.Ativar(await layouts.PublicadaAsync(template.Id, ct) is not null);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.AtivacaoDeTemplate, $"template {template.CodigoQr}", ct);

        return template.ToSituacaoResponse();
    }

    public async Task<SituacaoTemplateResponse> ArquivarAsync(Guid id, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(id, ct);
        acesso.ExigirEscrita();
        template.Arquivar();
        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.ArquivamentoDeTemplate, $"template {template.CodigoQr}", ct);

        return template.ToSituacaoResponse();
    }

    private async Task<TemplateResponse> DetalharAsync(Template template, CancellationToken ct)
    {
        var publicado = await layouts.PublicadaAsync(template.Id, ct);
        var referencia = publicado ?? await layouts.DeReferenciaAsync(template.Id, template.OrigemMaster, ct);
        var gravadas = await posicoes.ListarAsync(template.Id, ct);
        var calibracao = await calibracoes.AtualAsync(template.Id, ct);
        var emUso = await avaliacoes.TemplateEmUsoAsync(template.Id, ct);
        var temDesenho = (await desenhos.ComDesenhoAsync([template.Id], ct)).Contains(template.Id);

        return template.ToResponse(
            emUso, publicado, calibracao?.Versao ?? 0,
            RegrasPosicao.Completar(gravadas.Select(p => p.Valor), referencia?.Qr), temDesenho);
    }

    private static OrigemDoMaster? Origem(SalvarTemplateRequest request)
        => request.OrigemMaster is { } origem ? Enum.Parse<OrigemDoMaster>(origem) : null;

    private async Task ExigirCodigoLivreAsync(int codigoQr, long? ignorarId, CancellationToken ct)
    {
        if (await templates.ExisteCodigoQrAsync(codigoQr, ignorarId, ct))
        {
            throw Erro.Duplicado("Já existe um template com este código do QR.");
        }
    }

    private async Task<ImagemDeMaster> ValidarMasterAsync(Template template, byte[] png, CancellationToken ct)
    {
        var (largura, altura) = ImagemHelper.DimensoesPng(png) ?? throw Erro.TipoNaoSuportado("Envie o master em PNG.");
        if (ImagemHelper.ProblemaDeDimensoes(largura, altura) is { } problema)
        {
            throw Erro.Validacao("arquivo", problema);
        }

        if (await layouts.PublicadaAsync(template.Id, ct) is { } publicado
            && !ImagemHelper.MesmaProporcao(largura, altura, publicado.Largura, publicado.Altura))
        {
            throw Erro.Validacao("arquivo", "A proporção não coincide com a do layout publicado.");
        }

        try
        {
            return motor.NormalizarMaster(png);
        }
        catch (InvalidDataException)
        {
            throw Erro.Validacao("arquivo", "O PNG não pôde ser lido.");
        }
    }
}
