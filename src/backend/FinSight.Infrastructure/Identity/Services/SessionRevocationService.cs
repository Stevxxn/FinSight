
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class SessionRevocationService(
    FinSightDbContext context)
{
    internal async Task RevokeLockedSessionAsync(
        AuthenticationSession session,
        SessionRevocationReason reason,
        DateTime utcNow,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Session revocation requires an active transaction.");
        }

        session.Revoke(reason, utcNow);

        var tokens = await context.RefreshTokens
            .Where(token =>
                token.SessionId == session.Id
                && token.RevokedAtUtc == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.Revoke(utcNow);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
