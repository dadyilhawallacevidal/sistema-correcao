using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaCorrecao.Cadastros.Infra.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/cadastros/ping")]
public sealed class PingCadastrosController : ControllerBase
{
    [HttpGet]
    public IActionResult Ping() => NoContent();
}
