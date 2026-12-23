using System.Text;
using System.Text.Json;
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

/// <summary>
/// O desenho do cartão: obter, salvar (mesmo com problemas de regra), prévia, renderizar e partir de um template
/// existente (contrato <c>api-desenho</c>).
/// </summary>
public sealed class DesenhoService(
    AcessoTemplates acesso,
    ITemplateRepositorio templates,
    IDesenhoLayoutRepositorio desenhos,
    IVersaoLayoutRepositorio layouts,
    IPosicaoRepositorio posicoes,
    IConsultaAvaliacoes avaliacoes,
    IArmazenamentoArquivos armazenamento,
    IDesenhistaDeMaster desenhista,
    IMotorDeDesenho motor,
    ILogosDoCliente logosDoCliente,
    IFilaJobs fila,
    IUnidadeDeTrabalho unidadeDeTrabalho) : IDesenhoService
{
    private const int LarguraDaPrevia = 1240;

    public async Task<DesenhoResponse> ObterAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        RegrasDoDesenhoHelper.ExigirDesenhavel(template);
        return await DetalharAsync(template, await DesenhoDeAsync(template, ct), ct);
    }

    public async Task<DesenhoResponse> SalvarAsync(
        Guid templateId, SalvarDesenhoRequest request, CancellationToken ct)
    {
        var template = await ObterParaEscritaAsync(templateId, ct);
        var leitura = EsquemaDoDesenho.Ler(request.Documento!.Value);
        var documento = leitura.Documento
            ?? throw Erro.Validacao(leitura.Erros.ToDictionary(e => e.Key, e => new[] { e.Value }));

        var desenho = await DesenhoDeAsync(template, ct);
        var novo = desenho.Revisao == 0;
        desenho.Salvar(documento, request.Revisao!.Value);
        await GravarAsync(desenho, novo, ct);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: desenho salvo", ct);

        return await DetalharAsync(template, desenho, ct);
    }

    public async Task<ArquivoAberto> PreviaAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        RegrasDoDesenhoHelper.ExigirDesenhavel(template);
        var documento = (await DesenhoDeAsync(template, ct)).Documento;

        // O teto do validador: acima dele, desenhar ocuparia a API à toa.
        if (ValidadorDeDesenho.BolhasDasGrades(documento) > ValidadorDeDesenho.BolhasParaConferirGeometria)
        {
            ExigirSemProblemas(
                [new(CodigosDeProblema.QuantidadeQuestoes, "Há bolhas demais para desenhar: confira as quantidades das grades.")]);
        }

        // Logo ou imagem indisponível sai como caixa vazia: a prévia é do rascunho, com ou sem problemas.
        var imagem = desenhista.Desenhar(
            documento, template.PerfilEfetivo(), await LogosAsync(ct), LarguraDaPrevia,
            await ImagensAsync(template, documento, ct));
        return new ArquivoAberto(new MemoryStream(imagem.Png, writable: false), "image/png", imagem.Png.Length);
    }

    public async Task<ExtracaoAceitaResponse> RenderizarAsync(
        Guid templateId, RenderizarDesenhoRequest request, CancellationToken ct)
    {
        var template = await ObterParaEscritaAsync(templateId, ct);
        if (await avaliacoes.TemplateEmUsoAsync(template.Id, ct))
        {
            throw Erro.EstadoInvalido(
                "Template em uso não gera outro cartão.", "Copie este desenho para um template novo.");
        }

        var desenho = await DesenhoDeAsync(template, ct);
        desenho.ExigirRevisao(request.Revisao!.Value);
        if (await layouts.ExtracaoEmAndamentoAsync(template.Id, ct))
        {
            throw Erro.EstadoInvalido("Já há uma geração ou extração em andamento.");
        }

        var logos = await LogosAsync(ct);
        var imagens = await ImagensAsync(template, desenho.Documento, ct);
        ExigirSemProblemas(Problemas(template, desenho.Documento, logos, imagens));

        var versao = await layouts.UltimaVersaoAsync(template.Id, ct) + 1;
        var layout = VersaoLayoutFactory.Create(template.Id, versao, request.Motivo!, desenho);
        layouts.Adicionar(layout);
        // Salvar antes de fotografar: o índice único garante que a pasta da versão é só desta geração.
        await SalvarSemCorridaAsync(() => Erro.EstadoInvalido("Já há uma geração ou extração em andamento."), ct);

        var jobId = await IniciarAsync(template, layout, desenho.Documento, logos, ct);
        await acesso.AuditarAsync(
            TiposAuditoria.Alteracao, $"template {template.CodigoQr}: desenho renderizado, layout {versao}", ct);

        return new ExtracaoAceitaResponse(jobId, layout.PublicId, versao);
    }

    public async Task<DesenhoResponse> ImportarAsync(
        Guid templateId, Guid origemTemplateId, ImportarDesenhoRequest request, CancellationToken ct)
    {
        var template = await ObterParaEscritaAsync(templateId, ct);
        var desenho = await DesenhoDeAsync(template, ct);
        desenho.ExigirRevisao(request.Revisao!.Value);
        var origem = origemTemplateId == templateId ? template : await acesso.ObterAsync(origemTemplateId, ct);
        RegrasDoDesenhoHelper.ExigirDesenhavel(origem);

        var (documento, importado) = await DaOrigemAsync(origem, ct);
        var novo = desenho.Revisao == 0;
        desenho.Substituir(documento, importado, origem.Id, request.Revisao.Value);
        await GravarAsync(desenho, novo, ct);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: desenho importado", ct);

        return await DetalharAsync(template, desenho, ct);
    }

    private static void ExigirSemProblemas(IReadOnlyList<ProblemaDeDesenho> problemas)
    {
        if (problemas.Count == 0)
        {
            return;
        }

        throw Erro.EstadoInvalido(
            "O desenho tem problemas.",
            "Corrija os problemas apontados e tente de novo.",
            problemas
                .GroupBy(p => p.ElementoId is { } id ? $"elementos.{id}" : "documento")
                .ToDictionary(g => g.Key, g => g.Select(p => p.Mensagem).Distinct().ToArray()));
    }

    private async Task<Template> ObterParaEscritaAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        template.ExigirOrigem(OrigemDoMaster.Desenho);
        RegrasDoDesenhoHelper.ExigirDesenhavel(template);
        return template;
    }

    private async Task<DesenhoLayout> DesenhoDeAsync(Template template, CancellationToken ct)
        => await desenhos.ObterAsync(template.Id, ct) ?? DesenhoLayoutFactory.Create(template.Id);

    private async Task GravarAsync(DesenhoLayout desenho, bool novo, CancellationToken ct)
    {
        if (novo)
        {
            desenhos.Adicionar(desenho);
        }

        // Duas primeiras gravações juntas: a segunda é o mesmo conflito de uma revisão antiga.
        await SalvarSemCorridaAsync(
            () => Erro.Conflito("Outra pessoa gravou o desenho depois que você o abriu. Recarregue antes de salvar."), ct);
    }

    /// <summary>Salva, trocando a violação do índice único de duas requisições simultâneas pelo erro do contrato.</summary>
    private async Task SalvarSemCorridaAsync(Func<ErroAplicacaoException> erroDaCorrida, CancellationToken ct)
    {
        try
        {
            await unidadeDeTrabalho.SalvarAsync(ct);
        }
        catch (ErroAplicacaoException erro) when (erro.Codigo == "duplicado")
        {
            throw erroDaCorrida();
        }
    }

    /// <summary>Copia o desenho da origem; sem desenho, converte o layout publicado dela.</summary>
    private async Task<(DocumentoDesenho Documento, bool Importado)> DaOrigemAsync(Template origem, CancellationToken ct)
    {
        if (await desenhos.ObterAsync(origem.Id, ct) is { } desenho)
        {
            return (desenho.Documento, desenho.Importado);
        }

        if (await layouts.PublicadaAsync(origem.Id, ct) is not { ArquivoLayout: { } arquivo })
        {
            throw Erro.EstadoInvalido("O template de origem não tem desenho nem layout publicado.");
        }

        var json = await armazenamento.LerBytesAsync(arquivo, ct) ?? throw Erro.NaoEncontrado();
        var gravadas = await posicoes.ListarAsync(origem.Id, ct);
        return (Converter(Encoding.UTF8.GetString(json), [.. gravadas.Select(p => p.Valor)]), true);
    }

    /// <summary>O layout é um arquivo: o que dele não virar um desenho válido é recusado, não gravado.</summary>
    private DocumentoDesenho Converter(string layoutJson, IReadOnlyList<Posicao> gravadas)
    {
        try
        {
            var convertido = ConversorDeLayout.Converter(motor.LerGeometria(layoutJson), gravadas);
            using var gravavel = JsonDocument.Parse(EsquemaDoDesenho.Serializar(convertido));
            if (EsquemaDoDesenho.Ler(gravavel.RootElement).Documento is { } documento)
            {
                return documento;
            }
        }
        // Conversão pura sobre o conteúdo do arquivo: qualquer falha dela é um layout inutilizável.
        catch (Exception erro) when (erro is InvalidDataException or JsonException or ArgumentException
            or InvalidOperationException or NullReferenceException or KeyNotFoundException or OverflowException)
        {
        }

        throw Erro.EstadoInvalido(
            "O layout publicado do template de origem não pode virar desenho.",
            "Desenhe o cartão deste template do zero.");
    }

    private async Task<DesenhoResponse> DetalharAsync(Template template, DesenhoLayout desenho, CancellationToken ct)
    {
        var logos = await LogosAsync(ct);
        var imagens = await ImagensAsync(template, desenho.Documento, ct);
        var origem = desenho.ImportadoDeTemplateId is { } id ? await templates.ObterPorIdAsync(id, ct) : null;

        return desenho.ToResponse(
            template.PerfilEfetivo(), logos, origem, Problemas(template, desenho.Documento, logos, imagens));
    }

    private async Task<LogosDoDesenho> LogosAsync(CancellationToken ct)
        => new(
            await logosDoCliente.ObterAsync(DonoDoLogo.Cliente, ct),
            await logosDoCliente.ObterAsync(DonoDoLogo.Empresa, ct));

    /// <summary>As imagens do repositório que o documento usa; a ausente fica de fora.</summary>
    private async Task<ImagensDoDesenho> ImagensAsync(Template template, DocumentoDesenho documento, CancellationToken ct)
    {
        var usadas = documento.ImagensReferenciadas();
        return usadas.Count == 0
            ? ImagensDoDesenho.Nenhuma
            : await ImagensDoDesenhoHelper.LerDoTemplateAsync(
                armazenamento, await acesso.ClienteAsync(ct), template.PublicId, usadas, ct);
    }

    /// <summary>As regras do domínio mais as que dependem do motor (agrupamento) e do cadastro de logos.</summary>
    private IReadOnlyList<ProblemaDeDesenho> Problemas(
        Template template, DocumentoDesenho documento, LogosDoDesenho logos, ImagensDoDesenho imagens)
    {
        var temFundo = documento.Pagina.Fundo is { Tipo: not TipoDeFundo.Nenhum } || documento.Pagina.MarcaDagua is not null;
        List<ProblemaDeDesenho> problemas =
        [
            .. ValidadorDeDesenho.Validar(
                documento, template, template.PerfilEfetivo(), desenhista.MedirTextos(documento, logos, imagens),
                imagens.PorId.ToDictionary(p => p.Key, p => new DimensoesDeImagem(p.Value.Largura, p.Value.Altura)),
                temFundo ? desenhista.MedirFundo(documento, imagens) : null),
        ];
        if (motor.VerificarAgrupamento(documento, template.QtdAlternativas) is { } agrupamento)
        {
            problemas.Add(agrupamento);
        }

        problemas.AddRange(documento.Elementos.OfType<ElementoLogo>()
            .Where(l => logos.De(l.Dono) is null)
            .Select(l => new ProblemaDeDesenho(
                CodigosDeProblema.LogoIndisponivel,
                "Não há logo em PNG ou JPEG de até 4000 × 4000 pixels para este componente: envie o logo ou remova o componente.",
                l.Id)));
        return problemas;
    }

    /// <summary>Fotografa o desenho e os logos e enfileira; sem job, a versão não pode ficar "Extraindo".</summary>
    private async Task<Guid> IniciarAsync(
        Template template, VersaoLayout layout, DocumentoDesenho documento, LogosDoDesenho logos, CancellationToken ct)
    {
        try
        {
            var cliente = await acesso.ClienteAsync(ct);
            await armazenamento.SalvarAsync(
                ChavesDeTemplateHelper.Desenho(cliente, template.PublicId, layout.Versao),
                Encoding.UTF8.GetBytes(EsquemaDoDesenho.Serializar(documento)), ct);
            await armazenamento.SalvarAsync(
                ChavesDeTemplateHelper.Perfil(cliente, template.PublicId, layout.Versao),
                DesenhoDaVersaoHelper.SerializarPerfil(template.PerfilEfetivo()), ct);
            await ImagensDoDesenhoHelper.CopiarParaAVersaoAsync(
                armazenamento, cliente, template.PublicId, layout.Versao, documento.ImagensReferenciadas(), ct);
            foreach (var dono in documento.Elementos.OfType<ElementoLogo>().Select(l => l.Dono).Distinct())
            {
                var logo = logos.De(dono)!;
                var extensao = logo.Tipo == "image/png" ? "png" : "jpg";
                await armazenamento.SalvarAsync(
                    ChavesDeTemplateHelper.Logo(cliente, template.PublicId, layout.Versao, dono, extensao),
                    logo.Conteudo, ct);
            }

            return await fila.EnfileirarAsync(JobDeRenderizacaoFactory.Create(template.PublicId, layout.PublicId), ct);
        }
        catch
        {
            layout.Falhar("Não foi possível iniciar a geração do cartão.");
            await unidadeDeTrabalho.SalvarAsync(CancellationToken.None);
            throw;
        }
    }
}
