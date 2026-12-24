using Microsoft.Extensions.Logging;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>Uma imagem que um desenho importado traz para o repositório do template.</summary>
/// <param name="IdNovo">
/// O <c>imagemId</c> nasceu nesta requisição: só esses arquivos podem ser desfeitos. Um id reaproveitado (cópia,
/// restauração) pode ser o de outra gravação confirmada.
/// </param>
public sealed record ImagemNova(Guid ImagemId, ImagemDoDesenho Imagem, bool Recuperada, bool IdNovo);

/// <summary>O que a troca do desenho faz com as imagens; nada é apagado antes de a transação fechar.</summary>
/// <param name="Documento">Sem as imagens que não couberam.</param>
/// <param name="Descartaveis">Arquivos de ids novos desta requisição: apagados se a gravação falhar.</param>
/// <param name="Substituidas">Recortes que saem: as linhas vão na transação, os arquivos depois dela.</param>
/// <param name="Recusadas">Imagens que passaram do limite do template.</param>
public sealed record PlanoDeImagens(
    DocumentoDesenho Documento, IReadOnlyList<Guid> Descartaveis, IReadOnlyList<Guid> Substituidas, int Recusadas);

/// <summary>O que as duas rotas de importação têm em comum: a vez, os prazos, a recuperação e as imagens.</summary>
public sealed class ImportacaoDeDesenho(
    AcessoTemplates acesso,
    IImagemDeTemplateRepositorio imagens,
    IArmazenamentoArquivos armazenamento,
    IRecuperadorDeConteudo recuperador,
    IMotorDeDesenho motor,
    SemaforoDeImportacao semaforo,
    PrazosDaImportacao prazos,
    TravasPorTemplate travas,
    ILogger<ImportacaoDeDesenho> logger)
{
    public PrazosDaImportacao Prazos => prazos;

    /// <summary>A vez de recuperar conteúdo (OCR), uma por servidor.</summary>
    public IDisposable Reservar() => semaforo.Reservar();

    /// <summary>A vez de gravar imagens no template: vale de <see cref="PrepararAsync"/> até o fim da gravação.</summary>
    public Task<IDisposable> TravarAsync(Template template, CancellationToken ct) => travas.AguardarAsync(template.Id, ct);

    /// <summary>
    /// Se as bolhas do layout estão no master (<see cref="ConferenciaPorDeteccao"/>). Falha na detecção conta como não
    /// conferido; o prazo total e o abandono da requisição, em <paramref name="ct"/>, interrompem a importação.
    /// </summary>
    public async Task<bool> ConferirMasterAsync(byte[] master, GeometriaGerada geometria, CancellationToken ct)
    {
        try
        {
            // A detecção do motor não recebe o token: no prazo, a espera é abandonada.
            var detectados = await Task.Run(() => motor.DetectarBolhas(master), ct).WaitAsync(ct);
            return ConferenciaPorDeteccao.Confere(geometria, detectados);
        }
        catch (Exception erro) when (!ct.IsCancellationRequested)
        {
            logger.LogWarning("Falha ao conferir um master pelas bolhas: {Tipo}", erro.GetType().Name);
            return false;
        }
    }

    /// <summary>
    /// Nulo quando falha ou passa do prazo da recuperação (a importação segue só com a geometria). O prazo total e o
    /// abandono da requisição, em <paramref name="ct"/>, interrompem a importação.
    /// </summary>
    public async Task<ConteudoRecuperado?> RecuperarAsync(
        byte[] master, DocumentoDesenho convertido, GeometriaGerada geometria, int vagas, CancellationToken ct)
    {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(prazos.Recuperacao);
        try
        {
            return await recuperador.RecuperarAsync(master, convertido, geometria, vagas, prazo.Token);
        }
        // Melhor esforço (FR-019): o recuperador registra a falha.
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>Quantos recortes o template ainda aceita, contando como livres os do desenho que será trocado.</summary>
    public async Task<int> VagasAsync(Template template, DocumentoDesenho atual, CancellationToken ct)
    {
        var usadas = atual.ImagensReferenciadas().ToHashSet();
        var linhas = await imagens.ListarAsync(template.Id, ct);
        return Math.Max(
            0, ImagemDeTemplate.Maximo - linhas.Count(i => !(i.Recuperada && usadas.Contains(i.ImagemId))));
    }

    /// <summary>
    /// Grava os arquivos das imagens que entram (ficam as maiores, até o limite do template) e marca no repositório as
    /// linhas novas e as dos recortes substituídos, para o chamador salvar tudo junto.
    /// </summary>
    public async Task<PlanoDeImagens> PrepararAsync(
        Template template, DocumentoDesenho atual, DocumentoDesenho novo, IReadOnlyList<ImagemNova> novas,
        CancellationToken ct)
    {
        var linhas = await imagens.ListarAsync(template.Id, ct);
        var (antes, depois) = (atual.ImagensReferenciadas().ToHashSet(), novo.ImagensReferenciadas().ToHashSet());
        var substituidas = linhas
            .Where(i => i.Recuperada && antes.Contains(i.ImagemId) && !depois.Contains(i.ImagemId))
            .ToList();
        var existentes = linhas.Select(i => i.ImagemId).ToHashSet();
        var entrantes = novas
            .Where(n => depois.Contains(n.ImagemId) && !existentes.Contains(n.ImagemId))
            .OrderByDescending(n => (long)n.Imagem.Largura * n.Imagem.Altura)
            .ToList();
        var cabem = Math.Max(0, ImagemDeTemplate.Maximo - (linhas.Count - substituidas.Count));
        var recusadas = entrantes.Skip(cabem).Select(n => n.ImagemId).ToHashSet();

        var cliente = await acesso.ClienteAsync(ct);
        List<Guid> descartaveis = [];
        try
        {
            foreach (var entrante in entrantes.Take(cabem))
            {
                // Antes de gravar: uma gravação pela metade também precisa sair.
                if (entrante.IdNovo)
                {
                    descartaveis.Add(entrante.ImagemId);
                }

                await ImagensDoDesenhoHelper.GravarAsync(
                    armazenamento, cliente, template.PublicId, entrante.ImagemId, entrante.Imagem.Conteudo, ct);
                imagens.Adicionar(ImagemDeTemplateFactory.Create(
                    template.Id, entrante.ImagemId, entrante.Imagem, entrante.Recuperada));
            }
        }
        catch
        {
            await ApagarAsync(template, descartaveis);
            throw;
        }

        foreach (var linha in substituidas)
        {
            imagens.Remover(linha);
        }

        return new PlanoDeImagens(
            ImagensDoDocumentoHelper.Remover(novo, recusadas), descartaveis, [.. substituidas.Select(i => i.ImagemId)],
            recusadas.Count);
    }

    /// <summary>Apaga os arquivos, sem falhar; vale mesmo com a requisição já abandonada.</summary>
    public async Task ApagarAsync(Template template, IReadOnlyList<Guid> imagemIds)
    {
        if (imagemIds.Count > 0)
        {
            await ImagensDoDesenhoHelper.ApagarSemFalharAsync(
                armazenamento, logger, await acesso.ClienteAsync(CancellationToken.None), template.PublicId, imagemIds);
        }
    }
}
