using FilterHub.Api.Auth;
using FilterHub.Api.RateLimiting;
using FilterHub.Application.Auth;
using FilterHub.Application.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FilterHub.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public sealed class AuthController(IAuthService auth) : ControllerBase
{
    /// <summary>Logs in. Returns an access token and sets the refresh token as an HttpOnly cookie.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitingSetup.LoginPolicy)]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status423Locked)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var result = await auth.LoginAsync(request, ct);
        RefreshCookie.Set(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return result.Response;
    }

    /// <summary>Rotates the refresh token from the cookie and returns a new access token.</summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<AuthResponse>> Refresh(CancellationToken ct)
    {
        try
        {
            var result = await auth.RefreshAsync(RefreshCookie.Read(Request), ct);
            RefreshCookie.Set(Response, result.RefreshToken, result.RefreshTokenExpiresAt);
            return result.Response;
        }
        catch (InvalidRefreshTokenException)
        {
            RefreshCookie.Clear(Response);
            throw;
        }
    }

    /// <summary>Revokes the refresh token from the cookie and clears the cookie.</summary>
    [HttpPost("logout")]
    [Authorize]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        await auth.LogoutAsync(RefreshCookie.Read(Request), ct);
        RefreshCookie.Clear(Response);
        return NoContent();
    }
}
