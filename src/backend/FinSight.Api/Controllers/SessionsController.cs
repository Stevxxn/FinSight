
using FinSight.Application.Authentication.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinSight.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class SessionsController(
    IRefreshTokenService refreshTokenService,
    ISessionManagementService sessionManagementService)
    : ControllerBase
{
    private const string RefreshCookieName =
        "__Secure-FinSight.RefreshToken";

    private const string RefreshCookiePath =
        "/api/auth";

    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        CancellationToken cancellationToken)
    {
        // Require a custom header for cookie-based renewal.
        if (!Request.Headers.TryGetValue(
                "X-FinSight-Request",
                out var requestHeader)
            || requestHeader.Count != 1
            || requestHeader[0] != "refresh")
        {
            return StatusCode(
                StatusCodes.Status403Forbidden,
                new
                {
                    code = "InvalidRefreshRequest",
                    message = "Refresh request rejected."
                });
        }

        Request.Cookies.TryGetValue(
            RefreshCookieName,
            out var rawRefreshToken);

        var result = await refreshTokenService.RefreshAsync(
            rawRefreshToken,
            cancellationToken);

        if (!result.Succeeded
            || result.AccessToken is null
            || result.User is null
            || result.SessionId is null
            || result.RefreshToken is null
            || result.RefreshTokenExpiresAtUtc is null)
        {
            DeleteRefreshCookie();

            return Unauthorized(new
            {
                code = "InvalidRefreshToken",
                message = "Authentication failed."
            });
        }

        Response.Cookies.Append(
            RefreshCookieName,
            result.RefreshToken,
            CreateRefreshCookieOptions(
                result.RefreshTokenExpiresAtUtc.Value));

        return Ok(new
        {
            accessToken = result.AccessToken.AccessToken,
            tokenType = result.AccessToken.TokenType,
            expiresAtUtc = result.AccessToken.ExpiresAtUtc,
            sessionId = result.SessionId,
            user = result.User
        });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        await sessionManagementService.LogoutAsync(
            userId,
            sessionId,
            cancellationToken);

        DeleteRefreshCookie();

        return NoContent();
    }

    [HttpPost("logout-all")]
    public async Task<IActionResult> LogoutAll(
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var userId,
                out _))
        {
            return Unauthorized();
        }

        await sessionManagementService.LogoutAllAsync(
            userId,
            cancellationToken);

        DeleteRefreshCookie();

        return NoContent();
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions(
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var userId,
                out var sessionId))
        {
            return Unauthorized();
        }

        var sessions =
            await sessionManagementService.GetSessionsAsync(
                userId,
                sessionId,
                cancellationToken);

        return Ok(sessions);
    }

    [HttpDelete("sessions/{id:guid}")]
    public async Task<IActionResult> RevokeSession(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var userId,
                out var currentSessionId))
        {
            return Unauthorized();
        }

        var revoked =
            await sessionManagementService.RevokeSessionAsync(
                userId,
                id,
                cancellationToken);

        if (!revoked)
        {
            return NotFound(new
            {
                code = "SessionNotFound",
                message = "Session not found."
            });
        }

        if (id == currentSessionId)
        {
            DeleteRefreshCookie();
        }

        return NoContent();
    }

    private bool TryGetIdentity(
        out Guid userId,
        out Guid sessionId)
    {
        var validUser = Guid.TryParse(
            User.FindFirst("sub")?.Value,
            out userId);

        var validSession = Guid.TryParse(
            User.FindFirst("sid")?.Value,
            out sessionId);

        return validUser
            && validSession
            && userId != Guid.Empty
            && sessionId != Guid.Empty;
    }

    private static CookieOptions CreateRefreshCookieOptions(
        DateTime? expiresAtUtc = null)
    {
        return new CookieOptions
        {
            HttpOnly = true,
            Secure = true,
            SameSite = SameSiteMode.Strict,
            Path = RefreshCookiePath,
            IsEssential = true,
            Expires = expiresAtUtc.HasValue
                ? new DateTimeOffset(expiresAtUtc.Value)
                : null
        };
    }

    private void DeleteRefreshCookie()
    {
        Response.Cookies.Delete(
            RefreshCookieName,
            CreateRefreshCookieOptions());
    }
}
