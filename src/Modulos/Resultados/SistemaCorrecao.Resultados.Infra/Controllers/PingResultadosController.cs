using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaCorrecao.Resultados.Infra.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/resultados/ping")]
public sealed class PingResultadosController : ControllerBase
{
    [HttpGet]
    public IActionResult Ping() => NoContent();
}
