
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class SessionLockService(
    FinSightDbContext context)
{
    public async Task<AuthenticationSession?> LockAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "Session locking requires an active transaction.");
        }

        var sessions = await context.AuthenticationSessions
            .FromSqlInterpolated(
                $"""
                SELECT *, xmin
                FROM auth_sessions
                WHERE id = {sessionId}
                FOR UPDATE
                """)
            .AsTracking()
            .ToListAsync(cancellationToken);

        var session = sessions.SingleOrDefault();

        if (session is not null)
        {
            await context.Entry(session)
                .ReloadAsync(cancellationToken);
        }

        return session;
    }
}
