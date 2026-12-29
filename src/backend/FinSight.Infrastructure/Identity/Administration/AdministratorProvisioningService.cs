using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Services;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Administration;

public sealed class AdministratorProvisioningService(
    FinSightDbContext context,
    UserManager<ApplicationUser> userManager,
    UserLockService userLockService,
    AdministrativeLockService administrativeLockService,
    SessionRevocationService revocationService,
    TimeProvider timeProvider)
{
    public async Task<AdministratorPromotionResult> PromoteAsync(
        Guid userId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(reason)
            || reason.Trim().Length >
                AdministrativeAuditEntry.MaximumReasonLength
            || reason.Trim().Any(char.IsControl))
        {
            return AdministratorPromotionResult.InvalidReason;
        }

        reason = reason.Trim();

        if (userId == Guid.Empty)
        {
            return AdministratorPromotionResult.InvalidAccount;
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await userLockService.LockAsync(
            userId,
            cancellationToken);

        if (user is null)
        {
            return AdministratorPromotionResult.UserNotFound;
        }

        if (!await userManager.IsEmailConfirmedAsync(user))
        {
            return AdministratorPromotionResult.EmailNotConfirmed;
        }

        if (await userManager.IsLockedOutAsync(user)
            || await administrativeLockService.IsLockedAsync(
                user.Id,
                cancellationToken))
        {
            return AdministratorPromotionResult.AccountLocked;
        }

        var roles = await userManager.GetRolesAsync(user);

        if (!roles.Contains(ApplicationRoles.User)
            || roles.Any(role =>
                role != ApplicationRoles.User
                && role != ApplicationRoles.Admin))
        {
            return AdministratorPromotionResult.InvalidAccount;
        }

        if (roles.Contains(ApplicationRoles.Admin))
        {
            return AdministratorPromotionResult.AlreadyAdministrator;
        }

        var roleResult = await userManager.AddToRoleAsync(
            user,
            ApplicationRoles.Admin);

        if (!roleResult.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            context.ChangeTracker.Clear();

            return AdministratorPromotionResult.IdentityOperationFailed;
        }

        await revocationService.RevokeAllWithinTransactionAsync(
            user.Id,
            SessionRevocationReason.AdministratorRevocation,
            cancellationToken);

        var auditEntry = new AdministrativeAuditEntry(
            actorUserId: null,
            targetUserId: user.Id,
            action: AdministrativeAction.AdministratorPromoted,
            source: AdministrativeSource.CommandLine,
            occurredAtUtc: timeProvider.GetUtcNow().UtcDateTime,
            reason: reason);

        context.AdministrativeAuditEntries.Add(auditEntry);

        await context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return AdministratorPromotionResult.Promoted;
    }
}
