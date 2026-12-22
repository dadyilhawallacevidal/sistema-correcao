using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Services;

public sealed class PosicaoService(
    AcessoTemplates acesso,
    IVersaoLayoutRepositorio layouts,
    IPosicaoRepositorio posicoes,
    IArmazenamentoArquivos armazenamento,
    IMotorDeLayout motor,
    IUnidadeDeTrabalho unidadeDeTrabalho) : IPosicaoService
{
    /// <summary>Substitui as cinco: campo omitido volta ao padrão.</summary>
    public async Task<PosicoesResponse> SalvarAsync(Guid templateId, SalvarPosicoesRequest request, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        var referencia = await layouts.DeReferenciaAsync(template.Id, ct);
        var informadas = request.Posicoes!.Select(p => p.ToDomain()).ToList();

        var erros = RegrasPosicao.Validar(informadas, await GeometriaAsync(template, referencia, ct));
        if (erros.Count > 0)
        {
            throw Erro.Validacao(erros.ToDictionary(e => e.Key, e => new[] { e.Value }));
        }

        var gravadas = (await posicoes.ListarAsync(template.Id, ct)).ToDictionary(p => p.Campo);
        foreach (var posicao in informadas)
        {
            if (gravadas.Remove(posicao.Campo, out var existente))
            {
                existente.Definir(posicao);
            }
            else
            {
                posicoes.Adicionar(PosicaoTemplateFactory.Create(template.Id, posicao));
            }
        }

        foreach (var sobra in gravadas.Values)
        {
            posicoes.Remover(sobra);
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: posições", ct);

        return new PosicoesResponse(
            [.. RegrasPosicao.Completar(informadas, referencia?.Qr).Select(p => p.ToResponse())]);
    }

    private async Task<GeometriaDaPagina> GeometriaAsync(Template template, VersaoLayout? layout, CancellationToken ct)
    {
        if (layout is null)
        {
            var altura = template.MasterAltura ?? RegrasTemplate.AlturaPadrao;
            return new GeometriaDaPagina(new Area(0, 0, RegrasTemplate.LarguraNormalizada, altura), null, []);
        }

        var json = await armazenamento.LerBytesAsync(layout.ArquivoLayout!, ct) ?? throw Erro.NaoEncontrado();
        return new GeometriaDaPagina(
            new Area(0, 0, layout.Largura, layout.Altura), layout.Qr, motor.Bolhas(System.Text.Encoding.UTF8.GetString(json)));
    }
}
