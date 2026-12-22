using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SistemaCorrecao.Api.Seguranca;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Identidade.Contracts;

namespace SistemaCorrecao.Api.Controllers;

[ApiController]
[Authorize(Policy = Politicas.AdminCliente)]
[Route("api/v1/usuarios")]
public sealed class UsuariosController(IUsuarioService usuarios) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<UsuarioItemResponse>> Listar([FromQuery] FiltroUsuariosRequest filtro, CancellationToken ct)
        => usuarios.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<UsuarioResponse> Obter(Guid id, CancellationToken ct) => usuarios.ObterAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<UsuarioCriadoResponse>> Criar(CriarUsuarioRequest request, CancellationToken ct)
    {
        var criado = await usuarios.CriarAsync(request, ct);
        return Created($"/api/v1/usuarios/{criado.Id}", criado);
    }

    [HttpPut("{id}")]
    public Task<UsuarioResponse> Atualizar(Guid id, AtualizarUsuarioRequest request, CancellationToken ct)
        => usuarios.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
    {
        await usuarios.DesativarAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id}/redefinir-senha")]
    public Task<SenhaTemporariaResponse> RedefinirSenha(Guid id, CancellationToken ct) => usuarios.RedefinirSenhaAsync(id, ct);

    [HttpGet("{id}/vinculos")]
    public Task<IReadOnlyList<VinculoResponse>> Vinculos(Guid id, CancellationToken ct) => usuarios.ListarVinculosAsync(id, ct);

    [HttpPut("{id}/vinculos/{clienteId}")]
    public async Task<ActionResult<VinculoResponse>> DefinirVinculo(
        Guid id,
        Guid clienteId,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] DefinirVinculoRequest? request,
        CancellationToken ct)
    {
        var (vinculo, criado) = await usuarios.DefinirVinculoAsync(id, clienteId, request ?? new DefinirVinculoRequest(null), ct);
        return StatusCode(criado ? StatusCodes.Status201Created : StatusCodes.Status200OK, vinculo);
    }

    [HttpDelete("{id}/vinculos/{clienteId}")]
    public async Task<IActionResult> RemoverVinculo(Guid id, Guid clienteId, CancellationToken ct)
    {
        await usuarios.RemoverVinculoAsync(id, clienteId, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = Politicas.AdminCliente)]
[Route("api/v1/perfis")]
public sealed class PerfisController(IUsuarioService usuarios) : ControllerBase
{
    [HttpGet]
    public IReadOnlyList<PerfilResponse> Listar() => usuarios.ListarPerfis();
}
