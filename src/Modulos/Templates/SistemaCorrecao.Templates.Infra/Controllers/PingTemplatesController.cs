using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaCorrecao.Templates.Infra.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/templates/ping")]
public sealed class PingTemplatesController : ControllerBase
{
    [HttpGet]
    public IActionResult Ping() => NoContent();
}
