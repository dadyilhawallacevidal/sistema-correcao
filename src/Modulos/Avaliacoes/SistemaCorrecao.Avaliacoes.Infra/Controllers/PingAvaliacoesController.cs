using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SistemaCorrecao.Avaliacoes.Infra.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/avaliacoes/ping")]
public sealed class PingAvaliacoesController : ControllerBase
{
    [HttpGet]
    public IActionResult Ping() => NoContent();
}
