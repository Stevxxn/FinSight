using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinSight.Api.Controllers;

[ApiController]
[Route("api/auth/google")]
[AllowAnonymous]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class GoogleAuthController(
    GoogleChallengeService challengeService,
    GoogleAuthenticationService authenticationService)
    : ControllerBase
{
    private const string ChallengeCookieName =
        "__Secure-FinSight.GoogleChallenge";

    private const string RefreshCookieName =
        "__Secure-FinSight.RefreshToken";

    [HttpPost("challenge")]
    public async Task<IActionResult> Challenge(
        CancellationToken cancellationToken)
    {
        var challenge = await challengeService.CreateAsync(
            cancellationToken);

        Response.Cookies.Append(
            ChallengeCookieName,
            challenge.BrowserBinding,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/auth/google",
                Expires = new DateTimeOffset(
                    challenge.ExpiresAtUtc),
                IsEssential = true
            });

        return Ok(new
        {
            nonce = challenge.Nonce,
            expiresAtUtc = challenge.ExpiresAtUtc
        });
    }

    [HttpPost]
    public async Task<IActionResult> Login(
        [FromBody] GoogleLoginRequest request,
        CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(
            ChallengeCookieName,
            out var browserBinding);

        Response.Cookies.Delete(
            ChallengeCookieName,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/auth/google"
            });

        var result = await authenticationService.LoginAsync(
            request.IdToken,
            browserBinding,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return Unauthorized(new
            {
                code = "GoogleAuthenticationFailed",
                message = "Authentication failed."
            });
        }

        Response.Cookies.Append(
            RefreshCookieName,
            result.RefreshToken!,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/api/auth",
                Expires = new DateTimeOffset(
                    result.RefreshTokenExpiresAtUtc!.Value),
                IsEssential = true
            });

        return Ok(new
        {
            accessToken = result.AccessToken!.AccessToken,
            tokenType = result.AccessToken.TokenType,
            expiresAtUtc = result.AccessToken.ExpiresAtUtc,
            sessionId = result.SessionId,
            user = result.User
        });
    }
}
