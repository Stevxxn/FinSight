using System.Security.Claims;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Tokens;

public sealed class JwtSessionValidator
{
    private readonly FinSightDbContext _context;
    private readonly TimeProvider _timeProvider;

    public JwtSessionValidator(
        FinSightDbContext context,
        TimeProvider timeProvider)
    {
        _context = context;
        _timeProvider = timeProvider;
    }

    public async Task<bool> ValidateAsync(
        ClaimsPrincipal principal,
        CancellationToken cancellationToken = default)
    {
        if (!TryReadGuid(principal, "sub", out var userId) ||
            !TryReadGuid(principal, "sid", out var sessionId) ||
            !TryReadGuid(principal, "jti", out _))
        {
            return false;
        }

        var tokenRoles = principal
            .FindAll("role")
            .Select(claim => claim.Value)
            .ToHashSet(StringComparer.Ordinal);

        if (tokenRoles.Count == 0 ||
            tokenRoles.Any(role =>
                role != ApplicationRoles.User &&
                role != ApplicationRoles.Admin))
        {
            return false;
        }

        var now = _timeProvider.GetUtcNow();
        var utcNow = now.UtcDateTime;

        var databaseRoles = await (
            from session in _context
                .Set<AuthenticationSession>()
                .AsNoTracking()

            join user in _context.Users
                on session.UserId equals user.Id

            join userRole in _context
                .Set<IdentityUserRole<Guid>>()
                on user.Id equals userRole.UserId

            join role in _context.Roles
                on userRole.RoleId equals role.Id

            where session.Id == sessionId
                && session.UserId == userId
                && session.CreatedAtUtc <= utcNow
                && session.ExpiresAtUtc > utcNow
                && session.RevokedAtUtc == null
                && !_context.AdministrativeLocks.Any(accountLock =>
                    accountLock.UserId == userId
                    && (accountLock.IsIndefinite
                        || accountLock.LockedUntilUtc > utcNow))
                && (!user.LockoutEnabled ||
                    user.LockoutEnd == null ||
                    user.LockoutEnd <= now)

            select role.Name
        ).ToListAsync(cancellationToken);

        if (databaseRoles.Count == 0 ||
            databaseRoles.Any(role => role is null))
        {
            return false;
        }

        return tokenRoles.SetEquals(
            databaseRoles.OfType<string>());
    }

    private static bool TryReadGuid(
        ClaimsPrincipal principal,
        string claimType,
        out Guid value)
    {
        value = Guid.Empty;

        var claims = principal
            .FindAll(claimType)
            .ToArray();

        return claims.Length == 1 &&
               Guid.TryParse(claims[0].Value, out value) &&
               value != Guid.Empty;
    }
}
