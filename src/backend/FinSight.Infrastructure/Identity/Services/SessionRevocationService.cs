using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class SessionRevocationService(
    FinSightDbContext context,
    SessionLockService sessionLockService,
    TimeProvider timeProvider)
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

    internal async Task<int> RevokeAllWithinTransactionAsync(
        Guid userId,
        SessionRevocationReason reason,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User identifier is required.",
                nameof(userId));
        }

        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(
                nameof(reason));
        }

        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Bulk session revocation requires an active transaction.");
        }

        var sessionIds = await context.AuthenticationSessions
            .AsNoTracking()
            .Where(session =>
                session.UserId == userId
                && session.RevokedAtUtc == null)
            .OrderBy(session => session.Id)
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);

        var revokedCount = 0;

        foreach (var sessionId in sessionIds)
        {
            var session = await sessionLockService.LockAsync(
                sessionId,
                cancellationToken);

            if (session is null
                || session.UserId != userId
                || session.IsRevoked())
            {
                continue;
            }

            var now = timeProvider.GetUtcNow().UtcDateTime;

            now = now.AddTicks(-(now.Ticks % 10));

            if (now < session.LastActivityAtUtc)
            {
                now = session.LastActivityAtUtc;
            }

            await RevokeLockedSessionAsync(
                session,
                reason,
                now,
                cancellationToken);

            revokedCount++;
        }

        return revokedCount;
    }
}
