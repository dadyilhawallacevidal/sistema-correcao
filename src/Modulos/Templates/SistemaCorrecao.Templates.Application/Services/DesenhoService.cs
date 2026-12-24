using System.Text;
using System.Text.Json;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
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
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IImagemDeTemplateRepositorio imagensDoTemplate,
    ImportacaoDeDesenho importacao) : IDesenhoService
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

        DesenhoLayout desenho;
        // Sob a mesma trava de quem apaga imagem: o desenho não passa a usar uma imagem no meio da exclusão dela.
        using (await importacao.TravarAsync(template, ct))
        {
            desenho = await DesenhoDeAsync(template, ct);
            var novo = desenho.Revisao == 0;
            desenho.Salvar(documento, request.Revisao!.Value);
            await GravarAsync(desenho, novo, ct);
        }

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

        ImportacaoMontada montada;
        using var total = CancellationTokenSource.CreateLinkedTokenSource(ct);
        IDisposable? vez = null;
        try
        {
            total.CancelAfter(importacao.Prazos.Total);
            if (await desenhos.ObterAsync(origem.Id, total.Token) is { } copiado)
            {
                montada = await CopiarAsync(template, origem, copiado, total.Token);
            }
            else
            {
                var recuperar = request.RecuperarConteudo != false;
                vez = recuperar ? importacao.Reservar() : null;
                if (await layouts.PublicadaAsync(origem.Id, total.Token) is not { ArquivoLayout: not null } publicada)
                {
                    throw Erro.EstadoInvalido("O template de origem não tem desenho nem layout publicado.");
                }

                montada = await ConverterAsync(template, desenho, origem, publicada, recuperar, total.Token);
            }

            await SubstituirAsync(template, desenho, montada, origem.Id, request.Revisao.Value, total.Token);
        }
        catch (OperationCanceledException) when (Expirou(total, ct))
        {
            throw Erro.ImportacaoExpirou();
        }
        finally
        {
            vez?.Dispose();
        }

        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: desenho importado", ct);
        return (await DetalharAsync(template, desenho, ct)).ComImportacao(montada.Contagem, montada.Avisos);
    }

    public async Task<DesenhoResponse> ImportarDeArquivoAsync(
        Guid templateId, ImportarDeArquivoRequest request, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        template.ExigirOrigem(OrigemDoMaster.Arquivo);
        RegrasDoDesenhoHelper.ExigirDesenhavel(template);
        if (await avaliacoes.TemplateEmUsoAsync(template.Id, ct))
        {
            throw Erro.EstadoInvalido("Template em uso não troca a origem do master.");
        }

        if (!template.TemMaster)
        {
            throw Erro.EstadoInvalido("Este template ainda não tem master.", "Envie o master antes de levá-lo ao editor.");
        }

        var desenho = await DesenhoDeAsync(template, ct);
        desenho.ExigirRevisao(request.Revisao!.Value);
        var recuperar = request.RecuperarConteudo != false;
        using var total = CancellationTokenSource.CreateLinkedTokenSource(ct);
        total.CancelAfter(importacao.Prazos.Total);

        VersaoLayout layout;
        ImportacaoMontada montada;
        try
        {
            layout = await VersaoParaImportarAsync(template, request.VersaoLayout, total.Token);
            // Restaurar a foto de um desenho não reconhece texto: não disputa a vez.
            var desenhada = layout.Origem == OrigemLayout.Desenho;
            using var vez = recuperar && !desenhada ? importacao.Reservar() : null;
            montada = desenhada
                ? await RestaurarAsync(template, layout, total.Token)
                : await ConverterAsync(template, desenho, template, layout, recuperar, total.Token);
            await SubstituirAsync(template, desenho, montada, null, request.Revisao.Value, total.Token);
        }
        catch (OperationCanceledException) when (Expirou(total, ct))
        {
            throw Erro.ImportacaoExpirou();
        }

        await acesso.AuditarAsync(
            TiposAuditoria.Alteracao,
            $"template {template.CodigoQr}: cartão de arquivo levado ao editor, layout {layout.Versao}", ct);

        return (await DetalharAsync(template, desenho, ct)).ComImportacao(montada.Contagem, montada.Avisos);
    }

    /// <summary>O prazo total da importação estourou (e não foi a requisição que desistiu).</summary>
    private static bool Expirou(CancellationTokenSource total, CancellationToken requisicao)
        => total.IsCancellationRequested && !requisicao.IsCancellationRequested;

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

    /// <summary>
    /// Cópia do desenho de outro template, com as imagens dele. A que já existe no destino ganha outro id; a que sumiu
    /// da origem sai do desenho, com aviso.
    /// </summary>
    private async Task<ImportacaoMontada> CopiarAsync(
        Template template, Template origem, DesenhoLayout copiado, CancellationToken ct)
    {
        var documento = copiado.Documento;
        var usadas = documento.ImagensReferenciadas();
        if (origem.Id == template.Id || usadas.Count == 0)
        {
            return new ImportacaoMontada(documento, copiado.Importado, [], null, []);
        }

        var cliente = await acesso.ClienteAsync(ct);
        var lidas = await ImagensDoDesenhoHelper.LerDoTemplateAsync(armazenamento, cliente, origem.PublicId, usadas, ct);
        var ausentes = usadas.Where(id => lidas.De(id) is null).ToHashSet();
        var recuperadas = (await imagensDoTemplate.ListarAsync(origem.Id, ct))
            .Where(i => i.Recuperada).Select(i => i.ImagemId).ToHashSet();
        var ocupadas = (await imagensDoTemplate.ListarAsync(template.Id, ct)).Select(i => i.ImagemId).ToHashSet();
        var doDestino = await ImagensDoDesenhoHelper.LerDoTemplateAsync(
            armazenamento, cliente, template.PublicId, ocupadas, ct);
        var porConteudo = doDestino.PorId
            .GroupBy(p => TextoHelper.Sha256Hex(p.Value.Conteudo), p => p.Key)
            .ToDictionary(g => g.Key, g => g.ToList());

        // A que o destino já tem, byte a byte (repetir a mesma cópia), é reaproveitada; a que só tem o mesmo id ganha outro.
        var trocas = new Dictionary<Guid, Guid>();
        var novos = new HashSet<Guid>();
        foreach (var (id, imagem) in lidas.PorId)
        {
            if (porConteudo.TryGetValue(TextoHelper.Sha256Hex(imagem.Conteudo), out var iguais))
            {
                trocas[id] = iguais.Contains(id) ? id : iguais[0];
            }
            else if (ocupadas.Contains(id))
            {
                trocas[id] = Guid.NewGuid();
                novos.Add(trocas[id]);
            }
        }

        return new ImportacaoMontada(
            ImagensDoDocumentoHelper.Trocar(ImagensDoDocumentoHelper.Remover(documento, ausentes), trocas),
            copiado.Importado,
            [
                .. lidas.PorId.Select(p =>
                {
                    var destino = trocas.GetValueOrDefault(p.Key, p.Key);
                    return new ImagemNova(destino, p.Value, recuperadas.Contains(p.Key), novos.Contains(destino));
                }),
            ],
            null,
            ausentes.Count > 0 ? [AvisoDeImportacao.ImagemAusente] : []);
    }

    /// <summary>A versão pedida ou, sem pedido, a de <see cref="MasterDaVersaoHelper"/>.</summary>
    private async Task<VersaoLayout> VersaoParaImportarAsync(Template template, int? versao, CancellationToken ct)
    {
        var layout = versao is { } pedida
            ? await acesso.ObterLayoutAsync(template, pedida, ct)
            : MasterDaVersaoHelper.Escolher(
                await layouts.PublicadaAsync(template.Id, ct), await layouts.ListarAsync(template.Id, ct),
                template.MasterHash);

        return layout is { TemGeometria: true }
            ? layout
            : throw Erro.EstadoInvalido("Não há versão de layout que possa ir para o editor.", "Extraia o layout primeiro.");
    }

    /// <summary>A versão que já foi desenhada volta como estava: o documento e as imagens da foto dela.</summary>
    private async Task<ImportacaoMontada> RestaurarAsync(Template template, VersaoLayout layout, CancellationToken ct)
    {
        var cliente = await acesso.ClienteAsync(ct);
        var documento = await DesenhoDaVersaoHelper.LerAsync(armazenamento, cliente, template.PublicId, layout.Versao, ct)
            ?? throw Erro.EstadoInvalido("O desenho desta versão não foi encontrado.");
        await TrocarParaDesenhoAsync(template, layout, ct);

        List<AvisoDeImportacao> avisos = [];
        var foto = await DesenhoDaVersaoHelper.LerPerfilAsync(armazenamento, cliente, template.PublicId, layout.Versao, ct);
        var atual = template.PerfilEfetivo();
        if (foto is not null
            && (!foto.Flags.SequenceEqual(atual.Flags, StringComparer.Ordinal) || foto.LetrasCodigo != atual.LetrasCodigo))
        {
            avisos.Add(AvisoDeImportacao.PerfilAlterado);
        }

        var usadas = documento.ImagensReferenciadas();
        var lidas = await ImagensDoDesenhoHelper.LerDaVersaoAsync(
            armazenamento, cliente, template.PublicId, layout.Versao, usadas, ct);
        var ausentes = usadas.Where(id => lidas.De(id) is null).ToHashSet();
        if (ausentes.Count > 0)
        {
            avisos.Add(AvisoDeImportacao.ImagemAusente);
        }

        return new ImportacaoMontada(
            ImagensDoDocumentoHelper.Remover(documento, ausentes), false,
            [.. lidas.PorId.Select(p => new ImagemNova(p.Key, p.Value, false, false))], null, avisos);
    }

    /// <summary>
    /// Converte a geometria do layout e, se pedido e o master for o dele (pelo hash ou pelas bolhas), recupera o
    /// conteúdo; sem nada recuperado,
    /// acrescenta a moldura e a linha.
    /// </summary>
    /// <param name="template">O destino.</param>
    /// <param name="origem">O dono do layout e do master.</param>
    private async Task<ImportacaoMontada> ConverterAsync(
        Template template, DesenhoLayout desenho, Template origem, VersaoLayout layout, bool recuperar,
        CancellationToken ct)
    {
        var json = await armazenamento.LerBytesAsync(layout.ArquivoLayout!, ct) ?? throw Erro.NaoEncontrado();
        var geometria = LerGeometria(Encoding.UTF8.GetString(json));
        var gravadas = await posicoes.ListarAsync(origem.Id, ct);
        var convertido = Converter(geometria, [.. gravadas.Select(p => p.Valor)]);
        if (template.Id == origem.Id && template.OrigemMaster == OrigemDoMaster.Arquivo)
        {
            await TrocarParaDesenhoAsync(template, layout, ct);
        }

        List<AvisoDeImportacao> avisos = [];
        ConteudoRecuperado? conteudo = null;
        if (recuperar)
        {
            if (origem.ArquivoMaster is null)
            {
                avisos.Add(AvisoDeImportacao.MasterIndisponivel);
            }
            else
            {
                var master = await armazenamento.LerBytesAsync(origem.ArquivoMaster, ct);
                // Hash igual dispensa a detecção; nulo (carga inicial) ou diferente, as bolhas decidem.
                var conferir = master is not null && layout.MasterHash != origem.MasterHash;
                if (conferir && !await importacao.ConferirMasterAsync(master!, geometria, ct))
                {
                    avisos.Add(AvisoDeImportacao.MasterDiferente);
                }
                else
                {
                    if (conferir)
                    {
                        avisos.Add(AvisoDeImportacao.MasterConferido);
                    }

                    if (master is not null)
                    {
                        var vagas = await importacao.VagasAsync(template, desenho.Documento, ct);
                        conteudo = await importacao.RecuperarAsync(master, convertido, geometria, vagas, ct);
                    }

                    if (conteudo is null)
                    {
                        avisos.Add(AvisoDeImportacao.RecuperacaoFalhou);
                    }
                }
            }
        }

        convertido = ImagensDoDocumentoHelper.Estilizar(
            ImagensDoDocumentoHelper.Rotular(convertido, conteudo?.Rotulos), conteudo?.Estilos);
        if (conteudo is { Elementos.Count: > 0 })
        {
            avisos.AddRange(conteudo.Avisos);
            return new ImportacaoMontada(
                convertido with { Elementos = [.. convertido.Elementos, .. conteudo.Elementos] },
                true,
                [.. conteudo.Recortes.Select(r => new ImagemNova(r.ImagemId, r.Imagem, true, true))],
                conteudo.Contagem,
                avisos);
        }

        avisos.AddRange(conteudo?.Avisos ?? []);
        return new ImportacaoMontada(
            convertido with
            {
                Elementos =
                [
                    .. convertido.Elementos,
                    .. ConversorDeLayout.EstruturaDeAlinhamento(geometria, convertido.Bolha.Raio),
                ],
            },
            true, [], conteudo?.Contagem, avisos);
    }

    /// <summary>
    /// O template passa a desenhar o cartão, com as quantidades do cadastro ou, se ele nunca publicou e não as diz, as
    /// do layout. Só é gravado junto com o desenho.
    /// </summary>
    private async Task TrocarParaDesenhoAsync(Template template, VersaoLayout layout, CancellationToken ct)
    {
        var porLinha = PerfilDeVersao.Da(template.VersaoTxtEfetiva).PorLinha;
        if (layout.QtdCodigoDeficiencia % porLinha != 0 || layout.QtdCodigoDeficiencia > PerfilDeVersao.CodigoMaximo)
        {
            throw Erro.CodigoDeficienciaInvalido(
                $"O layout tem {layout.QtdCodigoDeficiencia} letras; a versão do txt usa {porLinha} por linha.");
        }

        var nunca = template.PrimeiraPublicacaoEm is null;
        template.ConfigurarCartao(
            OrigemDoMaster.Desenho,
            nunca ? template.QtdFlags ?? layout.QtdFlags : null,
            nunca ? template.QtdCodigoDeficiencia ?? layout.QtdCodigoDeficiencia : null,
            emUso: false);
        foreach (var versao in await layouts.ListarAsync(template.Id, ct))
        {
            if (versao.Situacao == SituacaoLayout.Rascunho)
            {
                versao.Reavaliar(template);
            }
        }
    }

    /// <summary>Uma só gravação: o desenho, o template e as linhas de imagem; os arquivos saem depois dela.</summary>
    private async Task SubstituirAsync(
        Template template, DesenhoLayout desenho, ImportacaoMontada montada, long? origemId, int revisao,
        CancellationToken ct)
    {
        using var trava = await importacao.TravarAsync(template, ct);
        var plano = await importacao.PrepararAsync(template, desenho.Documento, montada.Documento, montada.Imagens, ct);
        try
        {
            var novo = desenho.Revisao == 0;
            desenho.Substituir(plano.Documento, montada.Importado, origemId, revisao);
            // O prazo vale até aqui: cancelado no meio do commit, o catch apagaria os arquivos de linhas gravadas.
            ct.ThrowIfCancellationRequested();
            await GravarAsync(desenho, novo, CancellationToken.None);
        }
        catch
        {
            await importacao.ApagarAsync(template, plano.Descartaveis);
            throw;
        }

        await importacao.ApagarAsync(template, plano.Substituidas);
        if (plano.Recusadas > 0)
        {
            montada.Avisos.Add(AvisoDeImportacao.LimiteImagens);
            if (montada.Contagem is { } contagem)
            {
                montada.Contagem = contagem with
                {
                    Imagens = Math.Max(0, contagem.Imagens - plano.Recusadas),
                    Ignorados = contagem.Ignorados + plano.Recusadas,
                };
            }
        }
    }

    private GeometriaGerada LerGeometria(string layoutJson)
    {
        try
        {
            return motor.LerGeometria(layoutJson);
        }
        catch (Exception erro) when (EhLayoutInutilizavel(erro))
        {
            throw LayoutSemDesenho();
        }
    }

    /// <summary>O layout é um arquivo: o que dele não virar um desenho válido é recusado, não gravado.</summary>
    private static DocumentoDesenho Converter(GeometriaGerada geometria, IReadOnlyList<Posicao> gravadas)
    {
        try
        {
            var convertido = ConversorDeLayout.Converter(geometria, gravadas, estrutura: false);
            using var gravavel = JsonDocument.Parse(EsquemaDoDesenho.Serializar(convertido));
            if (EsquemaDoDesenho.Ler(gravavel.RootElement).Documento is { } documento)
            {
                return documento;
            }
        }
        catch (Exception erro) when (EhLayoutInutilizavel(erro))
        {
        }

        throw LayoutSemDesenho();
    }

    /// <summary>Conversão pura sobre o conteúdo do arquivo: qualquer falha dela é um layout inutilizável.</summary>
    private static bool EhLayoutInutilizavel(Exception erro)
        => erro is InvalidDataException or JsonException or ArgumentException or InvalidOperationException
            or NullReferenceException or KeyNotFoundException or OverflowException;

    private static ErroAplicacaoException LayoutSemDesenho()
        => Erro.EstadoInvalido("O layout não pode virar desenho.", "Desenhe o cartão deste template do zero.");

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

    /// <summary>O desenho que uma importação vai gravar, com as imagens que ele traz e o que avisar.</summary>
    private sealed class ImportacaoMontada(
        DocumentoDesenho documento, bool importado, IReadOnlyList<ImagemNova> imagens, ContagemRecuperada? contagem,
        List<AvisoDeImportacao> avisos)
    {
        public DocumentoDesenho Documento => documento;

        public bool Importado => importado;

        public IReadOnlyList<ImagemNova> Imagens => imagens;

        public ContagemRecuperada? Contagem { get; set; } = contagem;

        public List<AvisoDeImportacao> Avisos => avisos;
    }
}
