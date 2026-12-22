using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using System.Text;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>Importa os layouts embutidos do motor para o cliente ativo; idempotente por código do QR.</summary>
public sealed class CargaInicialService(
    AcessoTemplates acesso,
    ITemplateRepositorio templates,
    IVersaoLayoutRepositorio layouts,
    IClienteAtual clientes,
    IOrigemDosMasters masters,
    IMotorDeLayout motor,
    IArmazenamentoArquivos armazenamento,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    TimeProvider relogio) : ICargaInicialService
{
    public async Task<CargaInicialResponse> ImportarAsync(CargaInicialRequest request, CancellationToken ct)
    {
        acesso.ExigirEscrita();
        var cliente = await clientes.ObterAsync(ct);
        var conjunto = request.Conjunto ?? cliente.Slug;
        // Os embutidos de outro município só quem administra a empresa importa.
        if (acesso.Perfil < Perfil.AdminEmpresa && !string.Equals(conjunto, cliente.Slug, StringComparison.OrdinalIgnoreCase))
        {
            throw Erro.AcessoNegado("Importe o conjunto do seu município ou peça ao administrador da empresa.");
        }

        var embutidos = motor.Embutidos(conjunto);
        if (embutidos.Count == 0)
        {
            throw Erro.Validacao("conjunto", "Conjunto desconhecido.");
        }

        var agora = relogio.GetUtcNow().UtcDateTime;
        var existentes = await templates.CodigosQrAsync(ct);
        List<int> semMaster = [];
        var criados = 0;

        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                foreach (var embutido in embutidos.Where(e => !existentes.Contains(e.CodigoQr)))
                {
                    var template = TemplateFactory.Create(embutido);
                    if (!await AnexarMasterAsync(template, cliente.PublicId, conjunto, embutido, ct))
                    {
                        semMaster.Add(embutido.CodigoQr);
                    }

                    templates.Adicionar(template);
                    await unidadeDeTrabalho.SalvarAsync(ct);
                    await PublicarAsync(template, cliente.PublicId, embutido, agora, ct);
                    criados++;
                }

                return true;
            },
            ct);
        await acesso.AuditarAsync(
            TiposAuditoria.CargaInicialDeTemplates, $"conjunto {conjunto}: {criados} criados", ct);

        return new CargaInicialResponse(criados, embutidos.Count - criados, semMaster);
    }

    private async Task PublicarAsync(
        Template template, Guid cliente, LayoutEmbutido embutido, DateTime agora, CancellationToken ct)
    {
        var json = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Layout(cliente, template.PublicId, 1), Encoding.UTF8.GetBytes(embutido.Layout.Json), ct);
        var referencia = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Referencia(cliente, template.PublicId, 1), embutido.Layout.Referencia, ct);

        layouts.Adicionar(VersaoLayout.CargaInicial(
            template,
            embutido.Layout.Resumo,
            new ArquivosDoLayout(json.Chave, referencia.Chave, json.Sha256, template.MasterHash),
            agora,
            acesso.UsuarioId));
        template.RegistrarPublicacao(agora);
        template.Ativar(temLayoutPublicado: true);
        await unidadeDeTrabalho.SalvarAsync(ct);
    }

    /// <summary>Master do diretório configurado, se houver e tiver a proporção do layout.</summary>
    private async Task<bool> AnexarMasterAsync(
        Template template, Guid cliente, string conjunto, LayoutEmbutido embutido, CancellationToken ct)
    {
        var png = await masters.LerAsync(conjunto, embutido.CodigoQr, ct);
        if (png is null
            || ImagemHelper.DimensoesPng(png) is not { } d
            || ImagemHelper.ProblemaDeDimensoes(d.Largura, d.Altura) is not null
            || !ImagemHelper.MesmaProporcao(d.Largura, d.Altura, embutido.Layout.Resumo.Largura, embutido.Layout.Resumo.Altura))
        {
            return false;
        }

        ImagemDeMaster imagem;
        try
        {
            imagem = motor.NormalizarMaster(png);
        }
        catch (InvalidDataException)
        {
            return false;
        }

        var arquivo = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Master(cliente, template.PublicId), imagem.Png, ct);
        template.DefinirMaster(arquivo.Chave, imagem.Largura, imagem.Altura, arquivo.Sha256);
        return true;
    }
}
