using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;

namespace FinSight.Infrastructure.Identity.Authorization;

public sealed class VerifiedAdministratorHandler(
    FinSightDbContext context)
    : AuthorizationHandler<VerifiedAdministratorRequirement>
{
    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext authorizationContext,
        VerifiedAdministratorRequirement requirement)
    {
        var principal = authorizationContext.User;

        if (principal.Identity?.IsAuthenticated != true
            || !principal.IsInRole(ApplicationRoles.Admin))
        {
            return;
        }

        var subjectClaims = principal
            .FindAll("sub")
            .ToArray();

        if (subjectClaims.Length != 1
            || !Guid.TryParse(
                subjectClaims[0].Value,
                out var userId)
            || userId == Guid.Empty)
        {
            return;
        }

        var cancellationToken =
            authorizationContext.Resource is HttpContext httpContext
                ? httpContext.RequestAborted
                : CancellationToken.None;

        var emailConfirmed = await context.Users
            .AsNoTracking()
            .AnyAsync(
                user => user.Id == userId
                    && user.EmailConfirmed,
                cancellationToken);

        if (emailConfirmed)
        {
            authorizationContext.Succeed(requirement);
        }
    }
}
