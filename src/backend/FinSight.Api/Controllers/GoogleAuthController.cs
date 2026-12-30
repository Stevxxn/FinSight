using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FinSight.Api.Security;
using Microsoft.AspNetCore.RateLimiting;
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


    [HttpPost("challenge")]
    [EnableRateLimiting(RateLimitPolicies.GoogleChallenge)]
    public async Task<IActionResult> Challenge(
        CancellationToken cancellationToken)
    {
        var challenge = await challengeService.CreateAsync(
            cancellationToken);

        AuthenticationCookies.AppendChallenge(
            Response,
            challenge.BrowserBinding,
            challenge.ExpiresAtUtc);

        return Ok(new
        {
            nonce = challenge.Nonce,
            expiresAtUtc = challenge.ExpiresAtUtc
        });
    }

    [HttpPost]
    [EnableRateLimiting(RateLimitPolicies.GoogleLogin)]
    public async Task<IActionResult> Login(
        [FromBody] GoogleLoginRequest request,
        CancellationToken cancellationToken)
    {
        Request.Cookies.TryGetValue(
            AuthenticationCookies.ChallengeCookieName,
            out var browserBinding);

        AuthenticationCookies.DeleteChallenge(
            Response);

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

        AuthenticationCookies.AppendRefresh(
            Response,
            result.RefreshToken!,
            result.RefreshTokenExpiresAtUtc!.Value);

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
