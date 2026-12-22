using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>Cada gravação cria uma versão imutável; vale só para leituras futuras (RN-35).</summary>
public sealed class CalibracaoService(
    AcessoTemplates acesso,
    ICalibracaoRepositorio calibracoes,
    IUnidadeDeTrabalho unidadeDeTrabalho) : ICalibracaoService
{
    public async Task<CalibracaoResponse> ObterAsync(Guid templateId, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        return (await calibracoes.AtualAsync(template.Id, ct)).ToResponse();
    }

    public async Task<CalibracaoResponse> SalvarAsync(
        Guid templateId, SalvarCalibracaoRequest request, CancellationToken ct)
    {
        var template = await acesso.ObterAsync(templateId, ct);
        acesso.ExigirEscrita();
        var versao = ((await calibracoes.AtualAsync(template.Id, ct))?.Versao ?? 0) + 1;
        var calibracao = CalibracaoTemplateFactory.Create(template.Id, versao, request.ToDomain());

        calibracoes.Adicionar(calibracao);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await acesso.AuditarAsync(TiposAuditoria.Calibracao, $"template {template.CodigoQr}: versão {versao}", ct);

        return calibracao.ToResponse();
    }
}
