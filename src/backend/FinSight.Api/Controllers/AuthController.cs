
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FinSight.Api.Security;
using Microsoft.AspNetCore.RateLimiting;
namespace FinSight.Api.Controllers;

[ApiController]
[Route("api/auth")]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class AuthController(
    IAuthenticationService authenticationService)
    : ControllerBase
{

[HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Register)]
    public async Task<IActionResult> Register(
        [FromBody] RegisterRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authenticationService.RegisterAsync(
            request,
            cancellationToken);

        if (result.Error == AuthenticationError.DuplicateEmail)
        {
            return Conflict(new
            {
                code = "RegistrationConflict",
                message = "Registration could not be completed."
            });
        }

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                code = "InvalidRegistration",
                errors = result.Errors
            });
        }

        return StatusCode(
            StatusCodes.Status201Created,
            result.User);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Login)]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var result = await authenticationService.LoginAsync(
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers.UserAgent.ToString(),
            cancellationToken);

        if (!result.Succeeded)
        {
            return Unauthorized(new
            {
                code = "InvalidCredentials",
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

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> Me(
        CancellationToken cancellationToken)
    {
        var subject = User.FindFirst("sub")?.Value;

        if (!Guid.TryParse(subject, out var userId)
            || userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var user = await authenticationService
            .GetCurrentUserAsync(
                userId,
                cancellationToken);

        return user is null
            ? Unauthorized()
            : Ok(user);
    }
}
