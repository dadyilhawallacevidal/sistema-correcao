using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Api.Seguranca;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;
using SistemaCorrecao.Tenancy.Contracts;

namespace SistemaCorrecao.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/publico")]
public sealed class PublicoController(IIdentidadePublicaService identidade) : ControllerBase
{
    [HttpGet("identidade")]
    [AllowAnonymous]
    public Task<IdentidadePublicaResponse> Identidade([FromQuery] string? dominio, CancellationToken ct)
        => identidade.ObterAsync(dominio, ct);
}

[ApiController]
[Authorize]
[Route("api/v1/empresas")]
public sealed class EmpresasController(IEmpresaService empresas, ILogoService logos)
    : MarcaControllerBase(logos, DonoDaLogo.Empresa)
{
    [HttpGet]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public Task<ResultadoPaginado<EmpresaResponse>> Listar([FromQuery] FiltroEmpresasRequest filtro, CancellationToken ct)
        => empresas.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public Task<EmpresaResponse> Obter(Guid id, CancellationToken ct) => empresas.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politicas.AdminGeral)]
    public async Task<ActionResult<EmpresaCriadaResponse>> Criar(CriarEmpresaRequest request, CancellationToken ct)
    {
        var criada = await empresas.CriarAsync(request, ct);
        return Created($"/api/v1/empresas/{criada.Id}", criada);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public Task<EmpresaResponse> Atualizar(Guid id, AtualizarEmpresaRequest request, CancellationToken ct)
        => empresas.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    [Authorize(Policy = Politicas.AdminGeral)]
    public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
    {
        await empresas.DesativarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize]
[Route("api/v1/clientes")]
public sealed class ClientesController(IClienteService clientes, ILogoService logos)
    : MarcaControllerBase(logos, DonoDaLogo.Cliente)
{
    [HttpGet]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public Task<ResultadoPaginado<ClienteResponse>> Listar([FromQuery] FiltroClientesRequest filtro, CancellationToken ct)
        => clientes.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public Task<ClienteResponse> Obter(Guid id, CancellationToken ct) => clientes.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public async Task<ActionResult<ClienteResponse>> Criar(CriarClienteRequest request, CancellationToken ct)
    {
        var criado = await clientes.CriarAsync(request, ct);
        return Created($"/api/v1/clientes/{criado.Id}", criado);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public Task<ClienteResponse> Atualizar(Guid id, AtualizarClienteRequest request, CancellationToken ct)
        => clientes.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    [Authorize(Policy = Politicas.AdminEmpresa)]
    public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
    {
        await clientes.DesativarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = Politicas.Leitor)]
[ExigeClienteAtivo]
[Route("api/v1/unidades")]
public sealed class UnidadesController(IUnidadeService unidades) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<UnidadeResponse>> Listar([FromQuery] FiltroUnidadesRequest filtro, CancellationToken ct)
        => unidades.ListarAsync(filtro, ct);

    [HttpGet("distritos")]
    public Task<IReadOnlyList<string>> Distritos(CancellationToken ct) => unidades.ListarDistritosAsync(ct);

    [HttpGet("{id}")]
    public Task<UnidadeResponse> Obter(Guid id, CancellationToken ct) => unidades.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<ActionResult<UnidadeResponse>> Criar(SalvarUnidadeRequest request, CancellationToken ct)
    {
        var criada = await unidades.CriarAsync(request, ct);
        return Created($"/api/v1/unidades/{criada.Id}", criada);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public Task<UnidadeResponse> Atualizar(Guid id, SalvarUnidadeRequest request, CancellationToken ct)
        => unidades.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    [Authorize(Policy = Politicas.AdminCliente)]
    public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
    {
        await unidades.DesativarAsync(id, ct);
        return NoContent();
    }
}
