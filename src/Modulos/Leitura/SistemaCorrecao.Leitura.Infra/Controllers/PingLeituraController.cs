using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaCorrecao.Leitura.Infra.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/leitura/ping")]
public sealed class PingLeituraController : ControllerBase
{
    [HttpGet]
    public IActionResult Ping() => NoContent();
}
