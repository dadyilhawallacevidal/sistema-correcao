using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Arquivos;

namespace SistemaCorrecao.Compartilhado.Web;

public sealed record JobAceitoResponse(Guid JobId);

public static class RespostasExtensions
{
    /// <summary>Operação longa (contrato do piloto): 202, <c>{ "jobId" }</c> e <c>Location</c> para o polling.</summary>
    public static AcceptedResult JobAceito(this ControllerBase controller, Guid jobId)
        => controller.Accepted($"/api/v1/jobs/{jobId}", new JobAceitoResponse(jobId));

    /// <summary>
    /// Download de dado de cliente: nunca fica em cache compartilhado nem no disco do navegador
    /// (o <c>nosniff</c> já vem em toda resposta). Com <paramref name="nome"/>, baixa como anexo.
    /// </summary>
    public static FileStreamResult ArquivoPrivado(this ControllerBase controller, ArquivoAberto arquivo, string? nome = null)
    {
        controller.Response.Headers.CacheControl = "private, no-store";
        return new FileStreamResult(arquivo.Conteudo, arquivo.TipoConteudo) { FileDownloadName = nome ?? string.Empty };
    }

    /// <summary>Mesmo cabeçalho, para conteúdo gerado na hora (CSV, PNG).</summary>
    public static FileContentResult ArquivoPrivado(
        this ControllerBase controller, byte[] conteudo, string tipoConteudo, string? nome = null)
    {
        controller.Response.Headers.CacheControl = "private, no-store";
        return new FileContentResult(conteudo, tipoConteudo) { FileDownloadName = nome ?? string.Empty };
    }
}
