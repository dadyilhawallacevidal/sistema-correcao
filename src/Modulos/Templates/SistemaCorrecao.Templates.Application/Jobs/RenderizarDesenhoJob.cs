using System.Globalization;
using System.Text;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Application.Jobs;

public sealed record RenderizarDesenhoParametros(Guid LayoutId);

/// <summary>
/// Gera a versão desenhada a partir da foto do desenho: <c>master.png</c>, <c>ref.png</c>, <c>layout.json</c> (a
/// geometria do documento, não a detectada), <c>previa.png</c> e os avisos da conferência. Repetir é seguro: a versão
/// concluída não é tocada e, antes disso, os arquivos são sobrescritos com as mesmas entradas.
/// </summary>
public sealed class RenderizarDesenhoJob(
    ITemplateRepositorio templates,
    IVersaoLayoutRepositorio layouts,
    IClienteAtual clientes,
    IArmazenamentoArquivos armazenamento,
    IDesenhistaDeMaster desenhista,
    IMotorDeDesenho motor,
    IMotorDeLayout motorDeLayout,
    IUnidadeDeTrabalho unidadeDeTrabalho) : IJobComFalha<RenderizarDesenhoParametros>
{
    private const int Passos = 3;

    public async Task ExecutarAsync(RenderizarDesenhoParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var layout = await layouts.ObterPorPublicIdAsync(parametros.LayoutId, ct)
            ?? throw new FalhaPermanenteException("A versão de layout não existe mais.");
        if (layout.Origem != OrigemLayout.Desenho
            || layout.Situacao is not (SituacaoLayout.Extraindo or SituacaoLayout.Falhou))
        {
            return;
        }

        if (layout.Situacao == SituacaoLayout.Falhou)
        {
            layout.ReiniciarExtracao();
            await unidadeDeTrabalho.SalvarAsync(ct);
        }

        try
        {
            await GerarAsync(layout, contexto, ct);
        }
        catch (FalhaPermanenteException erro)
        {
            layout.Falhar(erro.Message);
            await unidadeDeTrabalho.SalvarAsync(ct);
            throw;
        }
    }

    public async Task AoFalharAsync(RenderizarDesenhoParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var layout = await layouts.ObterPorPublicIdAsync(parametros.LayoutId, ct);
        if (layout?.Situacao == SituacaoLayout.Extraindo)
        {
            layout.Falhar("A geração do cartão falhou.");
            await unidadeDeTrabalho.SalvarAsync(ct);
        }
    }

    private async Task GerarAsync(VersaoLayout layout, IContextoJob contexto, CancellationToken ct)
    {
        var template = await templates.ObterPorIdAsync(layout.TemplateId, ct)
            ?? throw new FalhaPermanenteException("O template não existe mais.");
        var cliente = (await clientes.ObterAsync(ct)).PublicId;
        var documento = await DesenhoDaVersaoHelper.LerAsync(armazenamento, cliente, template.PublicId, layout.Versao, ct)
            ?? throw new FalhaPermanenteException("A cópia do desenho desta versão não foi encontrada.");
        var logos = await LogosAsync(documento, cliente, template.PublicId, layout.Versao, ct);
        // O perfil que passou nas regras ao renderizar, não o do cadastro de agora: se ele mudou, a publicação recusa.
        var perfil = await DesenhoDaVersaoHelper.LerPerfilAsync(
            armazenamento, cliente, template.PublicId, layout.Versao, ct)
            ?? throw new FalhaPermanenteException("A cópia do desenho desta versão não foi encontrada.");
        await contexto.DefinirTotalAsync(Passos, ct);

        var imagens = await ImagensAsync(documento, cliente, template.PublicId, layout.Versao, ct);
        var master = desenhista.Desenhar(documento, perfil, logos, imagens: imagens);
        var arquivoDoMaster = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.MasterDaVersao(cliente, template.PublicId, layout.Versao), master.Png, ct);
        await contexto.AvancarAsync(1, 0, ct);

        var geometria = GeometriaDoDesenho.Bolhas(documento, perfil);
        var json = motor.SerializarLayout(
            template.CodigoQr.ToString(CultureInfo.InvariantCulture), template.VersaoTxtEfetiva, geometria);
        var referencia = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Referencia(cliente, template.PublicId, layout.Versao),
            motor.GerarReferencia(master.Referencia ?? master.Png), ct);
        var arquivoDoLayout = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Layout(cliente, template.PublicId, layout.Versao), Encoding.UTF8.GetBytes(json), ct);
        await contexto.AvancarAsync(1, 0, ct);

        var conferencia = ConferenciaDoDesenho.Conferir(
            documento, geometria, motor.DetectarBolhas(master.Png), desenhista.MedirTextos(documento, logos, imagens),
            motor.ContarQuestoes);
        await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Previa(cliente, template.PublicId, layout.Versao),
            motorDeLayout.Previa(master.Png, json), ct);
        layout.ConcluirExtracao(
            geometria.Resumo(master.Largura, master.Altura),
            new ArquivosDoLayout(
                arquivoDoLayout.Chave, referencia.Chave, arquivoDoLayout.Sha256, arquivoDoMaster.Sha256),
            template,
            [.. master.Avisos, .. conferencia]);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await contexto.AvancarAsync(1, 0, ct);
    }

    /// <summary>As fotos das imagens: o repositório do template não muda o cartão já gerado.</summary>
    private async Task<ImagensDoDesenho> ImagensAsync(
        DocumentoDesenho documento, Guid cliente, Guid template, int versao, CancellationToken ct)
    {
        var usadas = documento.ImagensReferenciadas();
        var imagens = await ImagensDoDesenhoHelper.LerDaVersaoAsync(armazenamento, cliente, template, versao, usadas, ct);
        return imagens.PorId.Count == usadas.Count
            ? imagens
            : throw new FalhaPermanenteException("Uma imagem usada no desenho não foi encontrada.");
    }

    /// <summary>As fotos dos logos tiradas ao renderizar: mudar o cadastro depois não muda o cartão.</summary>
    private async Task<LogosDoDesenho> LogosAsync(
        DocumentoDesenho documento, Guid cliente, Guid template, int versao, CancellationToken ct)
    {
        var logos = LogosDoDesenho.Nenhum;
        foreach (var dono in documento.Elementos.OfType<ElementoLogo>().Select(l => l.Dono).Distinct())
        {
            var imagem = await LogoAsync(dono, "png", "image/png") ?? await LogoAsync(dono, "jpg", "image/jpeg")
                ?? throw new FalhaPermanenteException("O logo usado no desenho não foi encontrado.");
            logos = dono == DonoDoLogo.Cliente ? logos with { Cliente = imagem } : logos with { Empresa = imagem };
        }

        return logos;

        async Task<ImagemDeLogo?> LogoAsync(DonoDoLogo dono, string extensao, string tipo)
            => await armazenamento.LerBytesAsync(
                ChavesDeTemplateHelper.Logo(cliente, template, versao, dono, extensao), ct) is { } bytes
                ? new ImagemDeLogo(bytes, tipo)
                : null;
    }
}
