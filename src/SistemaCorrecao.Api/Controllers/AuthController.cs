using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using SistemaCorrecao.Api.Seguranca;
using SistemaCorrecao.Identidade.Contracts;

namespace SistemaCorrecao.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/v1/auth")]
public sealed class AuthController(IAutenticacaoService autenticacao) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(LimiteDeLogin.Politica)]
    public Task<AuthResponse> Login(LoginRequest request, CancellationToken ct) => autenticacao.LoginAsync(request, ct);

    [HttpPost("refresh")]
    [AllowAnonymous]
    public Task<AuthResponse> Refresh(RefreshRequest request, CancellationToken ct) => autenticacao.RefreshAsync(request, ct);

    [HttpPost("logout")]
    [PermiteTrocaSenhaPendente]
    [PermiteSessaoRevogada]
    public async Task<IActionResult> Logout(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] LogoutRequest? request,
        CancellationToken ct)
    {
        await autenticacao.LogoutAsync(request, ct);
        return NoContent();
    }

    [HttpPost("trocar-cliente")]
    public Task<AuthResponse> TrocarCliente(TrocarClienteRequest request, CancellationToken ct)
        => autenticacao.TrocarClienteAsync(request, ct);

    [HttpGet("me")]
    [PermiteTrocaSenhaPendente]
    public Task<EuResponse> Eu(CancellationToken ct) => autenticacao.ObterEuAsync(ct);

    [HttpPost("trocar-senha")]
    [PermiteTrocaSenhaPendente]
    public Task<AuthResponse> TrocarSenha(TrocarSenhaRequest request, CancellationToken ct)
        => autenticacao.TrocarSenhaAsync(request, ct);
}
