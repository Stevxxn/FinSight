
using System.Data;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class SessionManagementService(
    FinSightDbContext context,
    SessionLockService sessionLockService,
    SessionRevocationService revocationService,
    TimeProvider timeProvider)
    : ISessionManagementService
{
    public async Task<IReadOnlyList<SessionInfo>> GetSessionsAsync(
        Guid userId,
        Guid currentSessionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            return Array.Empty<SessionInfo>();
        }

        var now = GetUtcNow();

        return await context.AuthenticationSessions
            .AsNoTracking()
            .Where(session =>
                session.UserId == userId
                && session.RevokedAtUtc == null
                && session.CreatedAtUtc <= now
                && session.ExpiresAtUtc > now)
            .OrderByDescending(session =>
                session.Id == currentSessionId)
            .ThenByDescending(session =>
                session.LastActivityAtUtc)
            .ThenBy(session => session.Id)
            .Select(session => new SessionInfo(
                session.Id,
                session.CreatedAtUtc,
                session.ExpiresAtUtc,
                session.LastActivityAtUtc,
                session.IpAddress,
                session.UserAgent,
                session.Id == currentSessionId))
            .ToListAsync(cancellationToken);
    }

    public Task<bool> LogoutAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return RevokeAsync(
            userId,
            sessionId,
            SessionRevocationReason.UserLogout,
            cancellationToken);
    }

    public Task<bool> RevokeSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return RevokeAsync(
            userId,
            sessionId,
            SessionRevocationReason.UserSessionRevocation,
            cancellationToken);
    }

    public async Task<int> LogoutAllAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            return 0;
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var sessionIds = await context.AuthenticationSessions
            .AsNoTracking()
            .Where(session =>
                session.UserId == userId
                && session.RevokedAtUtc == null)
            .OrderBy(session => session.Id)
            .Select(session => session.Id)
            .ToListAsync(cancellationToken);

        var revokedCount = 0;

        // Acquire session locks in a deterministic order.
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

            var now = GetRevocationTime(session);

            await revocationService.RevokeLockedSessionAsync(
                session,
                SessionRevocationReason.UserLogoutAll,
                now,
                cancellationToken);

            revokedCount++;
        }

        await transaction.CommitAsync(cancellationToken);

        return revokedCount;
    }

    private async Task<bool> RevokeAsync(
        Guid userId,
        Guid sessionId,
        SessionRevocationReason reason,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty
            || sessionId == Guid.Empty)
        {
            return false;
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var belongsToUser =
            await context.AuthenticationSessions
                .AsNoTracking()
                .AnyAsync(
                    session =>
                        session.Id == sessionId
                        && session.UserId == userId,
                    cancellationToken);

        if (!belongsToUser)
        {
            return false;
        }

        var session = await sessionLockService.LockAsync(
            sessionId,
            cancellationToken);

        if (session is null
            || session.UserId != userId)
        {
            return false;
        }

        // Repeated revocation is idempotent.
        if (session.IsRevoked())
        {
            await transaction.CommitAsync(cancellationToken);

            return true;
        }

        var now = GetRevocationTime(session);

        await revocationService.RevokeLockedSessionAsync(
            session,
            reason,
            now,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return true;
    }

    private DateTime GetUtcNow()
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return now.AddTicks(-(now.Ticks % 10));
    }

    private DateTime GetRevocationTime(
        AuthenticationSession session)
    {
        var now = GetUtcNow();

        return now < session.LastActivityAtUtc
            ? session.LastActivityAtUtc
            : now;
    }
}
