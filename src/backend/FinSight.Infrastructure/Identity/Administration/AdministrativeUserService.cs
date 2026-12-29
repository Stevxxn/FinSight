using FinSight.Application.Administration.Contracts;
using FinSight.Application.Administration.Interfaces;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Services;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Administration;

public sealed class AdministrativeUserService(
    FinSightDbContext context,
    UserManager<ApplicationUser> userManager,
    UserLockService userLockService,
    SessionLockService sessionLockService,
    SessionRevocationService sessionRevocationService,
    TimeProvider timeProvider)
    : IAdministrativeUserService
{
    private enum Operation
    {
        Lock,
        Unlock,
        RevokeSessions
    }

    public async Task<AdministrativeUserPage> GetUsersAsync(
        int page,
        int pageSize,
        string? search,
        CancellationToken cancellationToken = default)
    {
        var offset = ((long)page - 1) * pageSize;

        if (page < 1
            || pageSize is < 1 or > 100
            || offset > int.MaxValue
            || search?.Length > 254)
        {
            throw new ArgumentException(
                "Invalid pagination or search parameters.");
        }

        var query = context.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var normalizedSearch =
                userManager.NormalizeEmail(search.Trim())!;

            query = query.Where(user =>
                user.NormalizedEmail != null
                && user.NormalizedEmail.Contains(normalizedSearch));
        }

        var totalCount =
            await query.CountAsync(cancellationToken);

        var pageQuery = query
            .OrderBy(user => user.NormalizedEmail)
            .ThenBy(user => user.Id)
            .Skip((int)offset)
            .Take(pageSize);

        var users = await ReadUsersAsync(
            pageQuery,
            cancellationToken);

        return new AdministrativeUserPage(
            page,
            pageSize,
            totalCount,
            users);
    }

    public async Task<AdministrativeUserInfo?> GetUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var users = await ReadUsersAsync(
            context.Users
                .AsNoTracking()
                .Where(user => user.Id == userId),
            cancellationToken);

        return users.SingleOrDefault();
    }

    public Task<AdministrativeOperationResult> LockAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        LockUserRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            actorUserId,
            actorSessionId,
            targetUserId,
            request.Reason,
            Operation.Lock,
            request.IsIndefinite,
            request.LockedUntilUtc,
            cancellationToken);
    }

    public Task<AdministrativeOperationResult> UnlockAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        AdministrativeReasonRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            actorUserId,
            actorSessionId,
            targetUserId,
            request.Reason,
            Operation.Unlock,
            false,
            null,
            cancellationToken);
    }

    public Task<AdministrativeOperationResult> RevokeSessionsAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        AdministrativeReasonRequest request,
        CancellationToken cancellationToken = default)
    {
        return ExecuteAsync(
            actorUserId,
            actorSessionId,
            targetUserId,
            request.Reason,
            Operation.RevokeSessions,
            false,
            null,
            cancellationToken);
    }

    private async Task<AdministrativeOperationResult> ExecuteAsync(
        Guid actorUserId,
        Guid actorSessionId,
        Guid targetUserId,
        string? reason,
        Operation operation,
        bool isIndefinite,
        DateTimeOffset? lockedUntil,
        CancellationToken cancellationToken)
    {
        if (actorUserId == Guid.Empty
            || actorSessionId == Guid.Empty)
        {
            return new(
                AdministrativeOperationStatus.InvalidActorSession);
        }

        if (targetUserId == Guid.Empty
            || string.IsNullOrWhiteSpace(reason)
            || reason.Trim().Length >
                AdministrativeAuditEntry.MaximumReasonLength
            || reason.Trim().Any(char.IsControl))
        {
            return new(
                AdministrativeOperationStatus.InvalidRequest);
        }

        var normalizedReason = reason.Trim();

        if (operation == Operation.Lock
            && isIndefinite == lockedUntil.HasValue)
        {
            return new(
                AdministrativeOperationStatus.InvalidRequest);
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        // Acquire user locks in a consistent order.
        var userIds = new[] { actorUserId, targetUserId }
            .Distinct()
            .OrderBy(id => id);

        ApplicationUser? actor = null;
        ApplicationUser? target = null;

        foreach (var userId in userIds)
        {
            var user = await userLockService.LockAsync(
                userId,
                cancellationToken);

            if (userId == actorUserId)
            {
                actor = user;
            }

            if (userId == targetUserId)
            {
                target = user;
            }
        }

        if (actor is null)
        {
            return new(
                AdministrativeOperationStatus.InvalidActorSession);
        }

        if (!await userManager.IsInRoleAsync(
                actor,
                ApplicationRoles.Admin))
        {
            return new(
                AdministrativeOperationStatus.Forbidden);
        }

        var actorSession =
            await sessionLockService.LockAsync(
                actorSessionId,
                cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        now = now.AddTicks(-(now.Ticks % 10));

        if (actorSession is null
            || actorSession.UserId != actorUserId
            || actorSession.IsRevoked()
            || actorSession.ExpiresAtUtc <= now
            || actorSession.CreatedAtUtc > now)
        {
            return new(
                AdministrativeOperationStatus.InvalidActorSession);
        }

        var actorAdministrativelyLocked =
            await context.AdministrativeLocks.AnyAsync(
                accountLock =>
                    accountLock.UserId == actorUserId
                    && (accountLock.IsIndefinite
                        || accountLock.LockedUntilUtc > now),
                cancellationToken);

        if (!actor.EmailConfirmed
            || actorAdministrativelyLocked
            || await userManager.IsLockedOutAsync(actor))
        {
            return new(
                AdministrativeOperationStatus.Forbidden);
        }

        if (target is null)
        {
            return new(
                AdministrativeOperationStatus.UserNotFound);
        }

        if (actorUserId == targetUserId
            || await userManager.IsInRoleAsync(
                target,
                ApplicationRoles.Admin))
        {
            return new(
                AdministrativeOperationStatus.ProtectedAccount);
        }

        var existingLock =
            await context.AdministrativeLocks
                .SingleOrDefaultAsync(
                    accountLock =>
                        accountLock.UserId == targetUserId,
                    cancellationToken);

        var hasActiveLock =
            existingLock is not null
            && (existingLock.IsIndefinite
                || existingLock.LockedUntilUtc > now);

        AdministrativeAction action;

        var revokedSessions = 0;

        switch (operation)
        {
            case Operation.Lock:
            {
                var expiration = lockedUntil?.UtcDateTime;

                if (expiration.HasValue)
                {
                    expiration = expiration.Value.AddTicks(
                        -(expiration.Value.Ticks % 10));

                    if (expiration.Value <= now)
                    {
                        return new(
                            AdministrativeOperationStatus.InvalidRequest);
                    }
                }

                if (hasActiveLock)
                {
                    return new(
                        AdministrativeOperationStatus.AlreadyLocked);
                }

                // Replace expired administrative locks.
                if (existingLock is not null)
                {
                    context.AdministrativeLocks.Remove(existingLock);

                    await context.SaveChangesAsync(
                        cancellationToken);
                }

                var administrativeLock = new AdministrativeLock(
                    targetUserId,
                    actorUserId,
                    now,
                    expiration,
                    normalizedReason);

                context.AdministrativeLocks.Add(
                    administrativeLock);

                revokedSessions = await sessionRevocationService
                    .RevokeAllWithinTransactionAsync(
                        targetUserId,
                        SessionRevocationReason.AccountLocked,
                        cancellationToken);

                action = isIndefinite
                    ? AdministrativeAction.AccountIndefinitelyLocked
                    : AdministrativeAction.AccountTemporarilyLocked;

                break;
            }

            case Operation.Unlock:
            {
                if (!hasActiveLock)
                {
                    return new(
                        AdministrativeOperationStatus.NotLocked);
                }

                context.AdministrativeLocks.Remove(existingLock!);

                action = AdministrativeAction.AccountUnlocked;

                break;
            }

            case Operation.RevokeSessions:
            {
                revokedSessions = await sessionRevocationService
                    .RevokeAllWithinTransactionAsync(
                        targetUserId,
                        SessionRevocationReason.AdministratorRevocation,
                        cancellationToken);

                action = AdministrativeAction.SessionsRevoked;

                break;
            }

            default:
                throw new InvalidOperationException(
                    "Unsupported administrative operation.");
        }

        var auditEntry = new AdministrativeAuditEntry(
            actorUserId,
            targetUserId,
            action,
            AdministrativeSource.Api,
            now,
            normalizedReason);

        context.AdministrativeAuditEntries.Add(auditEntry);

        await context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new AdministrativeOperationResult(
            AdministrativeOperationStatus.Succeeded,
            revokedSessions);
    }

    private async Task<IReadOnlyList<AdministrativeUserInfo>>
        ReadUsersAsync(
            IQueryable<ApplicationUser> query,
            CancellationToken cancellationToken)
    {
        var users = await query
            .Select(user => new
            {
                user.Id,
                user.Email,
                user.EmailConfirmed,
                user.CreatedAtUtc,
                user.LockoutEnabled,
                user.LockoutEnd
            })
            .ToListAsync(cancellationToken);

        if (users.Count == 0)
        {
            return Array.Empty<AdministrativeUserInfo>();
        }

        var userIds = users
            .Select(user => user.Id)
            .ToArray();

        var roles = await (
            from userRole in context
                .Set<IdentityUserRole<Guid>>()
                .AsNoTracking()
            join role in context.Roles.AsNoTracking()
                on userRole.RoleId equals role.Id
            where userIds.Contains(userRole.UserId)
                && role.Name != null
            select new
            {
                userRole.UserId,
                Name = role.Name!
            })
            .ToListAsync(cancellationToken);

        var rolesByUser = roles.ToLookup(
            role => role.UserId,
            role => role.Name);

        var locks = await context.AdministrativeLocks
            .AsNoTracking()
            .Where(accountLock =>
                userIds.Contains(accountLock.UserId))
            .Select(accountLock => new
            {
                accountLock.UserId,
                accountLock.IsIndefinite,
                accountLock.LockedUntilUtc
            })
            .ToDictionaryAsync(
                accountLock => accountLock.UserId,
                cancellationToken);

        var now = timeProvider.GetUtcNow();

        return users.Select(user =>
        {
            var automaticallyLocked =
                user.LockoutEnabled
                && user.LockoutEnd.HasValue
                && user.LockoutEnd.Value > now;

            locks.TryGetValue(
                user.Id,
                out var accountLock);

            var administrativelyLocked =
                accountLock is not null
                && (accountLock.IsIndefinite
                    || accountLock.LockedUntilUtc > now.UtcDateTime);

            return new AdministrativeUserInfo(
                user.Id,
                user.Email,
                user.EmailConfirmed,
                user.CreatedAtUtc,
                rolesByUser[user.Id]
                    .OrderBy(role => role)
                    .ToArray(),
                automaticallyLocked,
                user.LockoutEnd,
                administrativelyLocked,
                administrativelyLocked
                    && accountLock!.IsIndefinite,
                administrativelyLocked
                    ? accountLock!.LockedUntilUtc
                    : null);
        }).ToArray();
    }
}
