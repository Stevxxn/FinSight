using FinSight.Application.Administration.Contracts;
using FinSight.Application.Administration.Interfaces;
using FinSight.Infrastructure.Identity.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using FinSight.Api.Security;
using Microsoft.AspNetCore.RateLimiting;
namespace FinSight.Api.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Policy = AuthorizationPolicies.AdministratorOnly)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class AdminUsersController(
    IAdministrativeUserService administrativeUserService)
    : ControllerBase
{
    [HttpGet]
    [EnableRateLimiting(RateLimitPolicies.AdministrativeRead)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        var offset = ((long)page - 1) * pageSize;

        if (page < 1
            || pageSize is < 1 or > 100
            || offset > int.MaxValue
            || search?.Length > 254)
        {
            return BadRequest(new
            {
                code = "InvalidQuery",
                message = "Invalid pagination or search parameters."
            });
        }

        var result = await administrativeUserService
            .GetUsersAsync(
                page,
                pageSize,
                search,
                cancellationToken);

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    [EnableRateLimiting(RateLimitPolicies.AdministrativeRead)]
    public async Task<IActionResult> GetUser(
        Guid id,
        CancellationToken cancellationToken)
    {
        var user = await administrativeUserService
            .GetUserAsync(id, cancellationToken);

        if (user is null)
        {
            return NotFound(new
            {
                code = "UserNotFound",
                message = "User not found."
            });
        }

        return Ok(user);
    }

    [HttpPost("{id:guid}/lock")]
    [EnableRateLimiting(RateLimitPolicies.AdministrativeWrite)]
    public async Task<IActionResult> LockUser(
        Guid id,
        [FromBody] LockUserRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var actorUserId,
                out var actorSessionId))
        {
            return Unauthorized();
        }

        var result = await administrativeUserService
            .LockAsync(
                actorUserId,
                actorSessionId,
                id,
                request,
                cancellationToken);

        return MapResult(result);
    }

    [HttpPost("{id:guid}/unlock")]
    [EnableRateLimiting(RateLimitPolicies.AdministrativeWrite)]
    public async Task<IActionResult> UnlockUser(
        Guid id,
        [FromBody] AdministrativeReasonRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var actorUserId,
                out var actorSessionId))
        {
            return Unauthorized();
        }

        var result = await administrativeUserService
            .UnlockAsync(
                actorUserId,
                actorSessionId,
                id,
                request,
                cancellationToken);

        return MapResult(result);
    }

    [HttpPost("{id:guid}/revoke-sessions")]
    [EnableRateLimiting(RateLimitPolicies.AdministrativeWrite)]
    public async Task<IActionResult> RevokeSessions(
        Guid id,
        [FromBody] AdministrativeReasonRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetIdentity(
                out var actorUserId,
                out var actorSessionId))
        {
            return Unauthorized();
        }

        var result = await administrativeUserService
            .RevokeSessionsAsync(
                actorUserId,
                actorSessionId,
                id,
                request,
                cancellationToken);

        return MapResult(result);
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

    private IActionResult MapResult(
        AdministrativeOperationResult result)
    {
        return result.Status switch
        {
            AdministrativeOperationStatus.Succeeded =>
                Ok(new
                {
                    revokedSessions = result.RevokedSessions
                }),

            AdministrativeOperationStatus.InvalidRequest =>
                BadRequest(new
                {
                    code = "InvalidAdministrativeRequest",
                    message = "The request is invalid."
                }),

            AdministrativeOperationStatus.InvalidActorSession =>
                Unauthorized(),

            AdministrativeOperationStatus.Forbidden =>
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        code = "Forbidden",
                        message = "Operation not permitted."
                    }),

            AdministrativeOperationStatus.ProtectedAccount =>
                StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        code = "ProtectedAccount",
                        message = "This account is protected."
                    }),

            AdministrativeOperationStatus.UserNotFound =>
                NotFound(new
                {
                    code = "UserNotFound",
                    message = "User not found."
                }),

            AdministrativeOperationStatus.AlreadyLocked =>
                Conflict(new
                {
                    code = "AccountAlreadyLocked",
                    message = "The account is already locked."
                }),

            AdministrativeOperationStatus.NotLocked =>
                Conflict(new
                {
                    code = "AccountNotLocked",
                    message = "The account is not administratively locked."
                }),

            _ => throw new InvalidOperationException(
                "Unsupported administrative result.")
        };
    }
}
