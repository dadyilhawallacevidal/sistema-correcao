using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Persistencia;

namespace SistemaCorrecao.Api.Controllers;

public sealed record SaudeResponse(string Status, string Versao, DateTime HoraServidor);

public sealed record ProntidaoResponse(string Status, IReadOnlyDictionary<string, string> Componentes);

[ApiController]
[AllowAnonymous]
[Route("api/v1/health")]
public sealed class HealthController(TimeProvider relogio) : ControllerBase
{
    private const string Saudavel = "Saudavel";
    private const string Degradado = "Degradado";

    private static readonly string Versao = typeof(HealthController).Assembly.GetName().Version!.ToString(3);

    /// <summary>Liveness: não toca no banco.</summary>
    [HttpGet]
    public SaudeResponse Vivo() => new(Saudavel, Versao, relogio.GetUtcNow().UtcDateTime);

    [HttpGet("ready")]
    public async Task<ActionResult<ProntidaoResponse>> Pronto(
        [FromServices] IVerificadorDeBanco banco,
        [FromServices] IArmazenamentoArquivos armazenamento,
        CancellationToken ct)
    {
        var bancoOk = await banco.EstaDisponivelAsync(ct);
        var arquivosOk = await armazenamento.EstaDisponivelAsync(ct);
        var tudoOk = bancoOk && arquivosOk;

        var resposta = new ProntidaoResponse(
            tudoOk ? Saudavel : Degradado,
            new Dictionary<string, string>
            {
                ["banco"] = bancoOk ? Saudavel : Degradado,
                ["armazenamento"] = arquivosOk ? Saudavel : Degradado,
            });

        return StatusCode(tudoOk ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable, resposta);
    }
}
