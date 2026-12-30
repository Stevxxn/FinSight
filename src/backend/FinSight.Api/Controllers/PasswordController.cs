using FinSight.Api.Security;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FinSight.Api.Controllers;

[ApiController]
[Route("api/auth")]
[Authorize]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None)]
public sealed class PasswordController(
    IPasswordChangeService passwordChangeService)
    : ControllerBase
{
    [HttpPost("change-password")]
    [EnableRateLimiting(RateLimitPolicies.ChangePassword)]
    public async Task<IActionResult> ChangePassword(
        [FromBody] ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(
                User.FindFirst("sub")?.Value,
                out var userId)
            || !Guid.TryParse(
                User.FindFirst("sid")?.Value,
                out var sessionId)
            || userId == Guid.Empty
            || sessionId == Guid.Empty)
        {
            return Unauthorized();
        }

        var result =
            await passwordChangeService.ChangePasswordAsync(
                userId,
                sessionId,
                request,
                cancellationToken);

        switch (result.Status)
        {
            case PasswordChangeStatus.Succeeded:
                AuthenticationCookies.DeleteRefresh(Response);

                return NoContent();

            case PasswordChangeStatus.InvalidSession:
            case PasswordChangeStatus.AccountLocked:
                AuthenticationCookies.DeleteRefresh(Response);

                return Unauthorized(new
                {
                    code = "AuthenticationFailed",
                    message = "Authentication failed."
                });

            case PasswordChangeStatus.InvalidCredentials:
                return BadRequest(new
                {
                    code = "InvalidCurrentPassword",
                    message = "The current password is incorrect."
                });

            case PasswordChangeStatus.PasswordUnavailable:
                return StatusCode(
                    StatusCodes.Status403Forbidden,
                    new
                    {
                        code = "PasswordUnavailable",
                        message =
                            "Password change is unavailable for this account."
                    });

            case PasswordChangeStatus.PasswordRejected:
                return BadRequest(new
                {
                    code = "PasswordRejected",
                    message =
                        "The new password does not meet security requirements."
                });

            case PasswordChangeStatus.InvalidRequest:
                return BadRequest(new
                {
                    code = "InvalidPasswordChange",
                    message = "The password change request is invalid."
                });

            default:
                throw new InvalidOperationException(
                    "Unexpected password change result.");
        }
    }
}
