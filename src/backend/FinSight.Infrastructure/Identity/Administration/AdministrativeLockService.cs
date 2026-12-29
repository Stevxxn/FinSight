using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Administration;

public sealed class AdministrativeLockService(
    FinSightDbContext context,
    TimeProvider timeProvider)
{
    public async Task<bool> IsLockedAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User identifier is required.",
                nameof(userId));
        }

        var now = timeProvider.GetUtcNow().UtcDateTime;

        return await context.AdministrativeLocks
            .AsNoTracking()
            .AnyAsync(
                accountLock =>
                    accountLock.UserId == userId
                    && (accountLock.IsIndefinite
                        || accountLock.LockedUntilUtc > now),
                cancellationToken);
    }
}
