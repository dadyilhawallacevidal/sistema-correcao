using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SistemaCorrecao.Api.Http;
using SistemaCorrecao.Api.Seguranca;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Tenancy.Contracts;

namespace SistemaCorrecao.Api.Controllers;

/// <summary>Logo de empresa e de cliente: mesmas rotas e mesmas regras (contrato, seção 6).</summary>
public abstract class MarcaControllerBase(ILogoService logos, DonoDaLogo dono) : ControllerBase
{
    [HttpPut("{id}/logo")]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    [SemBindingDeFormulario]
    [RequestSizeLimit(2 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<LogoResponse> EnviarLogo(Guid id, CancellationToken ct)
    {
        var arquivo = await LeitorDeUpload.LerAsync(Request, ct);
        return await logos.EnviarAsync(dono, id, arquivo.Conteudo, arquivo.TipoDeclarado, ct);
    }

    [HttpDelete("{id}/logo")]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public async Task<IActionResult> RemoverLogo(Guid id, CancellationToken ct)
    {
        await logos.RemoverAsync(dono, id, ct);
        return NoContent();
    }

    [HttpGet("{id}/logo")]
    [AllowAnonymous]
    public async Task<IActionResult> ObterLogo(Guid id, CancellationToken ct)
    {
        var logo = await logos.ObterAsync(dono, id, ct);

        Response.Headers.CacheControl = "public, max-age=86400";
        Response.Headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; sandbox";
        Response.Headers.ContentDisposition = "inline";

        // O resultado de arquivo responde 304 quando o If-None-Match confere.
        return new FileContentResult(logo.Conteudo, logo.TipoConteudo)
        {
            EntityTag = new EntityTagHeaderValue($"\"{logo.Hash}\""),
        };
    }
}
