using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Maintenance;

public sealed class SecurityMaintenanceService(
    FinSightDbContext context,
    SecurityMaintenanceSettings settings,
    TimeProvider timeProvider)
{
    public async Task<SecurityMaintenanceResult> RunAsync(
        CancellationToken cancellationToken = default)
    {
        settings.Validate();

        var now = timeProvider.GetUtcNow().UtcDateTime;
        var sessionCutoff = now.AddDays(-settings.SessionRetentionDays);
        var eventCutoff = now.AddDays(-settings.SecurityEventRetentionDays);

        await using var transaction =
            await context.Database.BeginTransactionAsync(cancellationToken);

        var challenges = await context.GoogleAuthenticationChallenges
            .Where(x => x.ExpiresAtUtc <= now)
            .OrderBy(x => x.ExpiresAtUtc)
            .ThenBy(x => x.Id)
            .Take(settings.BatchSize)
            .ExecuteDeleteAsync(cancellationToken);

        var events = await context.AdministrativeSecurityEvents
            .Where(x => x.OccurredAtUtc <= eventCutoff)
            .OrderBy(x => x.OccurredAtUtc)
            .ThenBy(x => x.Id)
            .Take(settings.BatchSize)
            .ExecuteDeleteAsync(cancellationToken);

        var sessions = await context.AuthenticationSessions
            .FromSqlInterpolated($"""
                SELECT *, xmin
                FROM auth_sessions
                WHERE expires_at_utc <= {sessionCutoff}
                   OR revoked_at_utc <= {sessionCutoff}
                ORDER BY id
                LIMIT {settings.BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        long deletedSessions = 0;
        long deletedTokens = 0;

        foreach (var session in sessions)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var tokens = context.RefreshTokens
                .Where(x => x.SessionId == session.Id);

            while (await tokens.AnyAsync(cancellationToken))
            {
                var deleted = await tokens
                    .Where(token => !context.RefreshTokens.Any(
                        previous =>
                            previous.SessionId == session.Id &&
                            previous.ReplacedByTokenId == token.Id))
                    .ExecuteDeleteAsync(cancellationToken);

                if (deleted == 0)
                {
                    throw new InvalidOperationException(
                        "Invalid refresh token chain.");
                }

                deletedTokens += deleted;
            }

            deletedSessions += await context.AuthenticationSessions
                .Where(x => x.Id == session.Id)
                .ExecuteDeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);

        return new SecurityMaintenanceResult(
            challenges,
            deletedSessions,
            deletedTokens,
            events);
    }
}
