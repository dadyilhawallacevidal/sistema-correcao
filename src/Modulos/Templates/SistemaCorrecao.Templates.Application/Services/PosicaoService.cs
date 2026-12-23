using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Helpers;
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
        template.ExigirOrigem(OrigemDoMaster.Arquivo);
        var referencia = await layouts.DeReferenciaAsync(template.Id, template.OrigemMaster, ct);
        var informadas = request.Posicoes!.Select(p => p.ToDomain()).ToList();

        var geometria = await GeometriaDaPaginaHelper.LerAsync(armazenamento, motor, template, referencia, ct);
        var erros = RegrasPosicao.ValidarConjunto(informadas, geometria);
        if (erros.Count > 0)
        {
            throw Erro.Validacao(erros.ToDictionary(e => e.Key, e => new[] { e.Value }));
        }

        await PosicoesHelper.SubstituirAsync(posicoes, template.Id, informadas, ct);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.Alteracao, $"template {template.CodigoQr}: posições", ct);

        return new PosicoesResponse(
            [.. RegrasPosicao.Completar(informadas, referencia?.Qr).Select(p => p.ToResponse())]);
    }
}
