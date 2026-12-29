using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class UserLockService(
    FinSightDbContext context)
{
    public async Task<ApplicationUser?> LockAsync(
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

        if (context.Database.CurrentTransaction is null)
        {
            throw new InvalidOperationException(
                "User locking requires an active transaction.");
        }

        var users = await context.Users
            .FromSqlInterpolated(
                $"""
                SELECT *
                FROM users
                WHERE "Id" = {userId}
                FOR UPDATE
                """)
            .AsTracking()
            .ToListAsync(cancellationToken);

        var user = users.SingleOrDefault();

        if (user is not null)
        {
            await context.Entry(user)
                .ReloadAsync(cancellationToken);
        }

        return user;
    }
}
