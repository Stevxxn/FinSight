using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class PasswordChangeService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    FinSightDbContext context,
    UserLockService userLockService,
    SessionLockService sessionLockService,
    AdministrativeLockService administrativeLockService,
    SessionRevocationService revocationService,
    TimeProvider timeProvider)
    : IPasswordChangeService
{
    public async Task<PasswordChangeResult> ChangePasswordAsync(
        Guid userId,
        Guid sessionId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (userId == Guid.Empty || sessionId == Guid.Empty)
        {
            return new(PasswordChangeStatus.InvalidSession);
        }

        if (string.IsNullOrEmpty(request.CurrentPassword)
            || request.CurrentPassword.Length > 128
            || string.IsNullOrEmpty(request.NewPassword)
            || request.NewPassword.Length is < 15 or > 128)
        {
            return new(PasswordChangeStatus.InvalidRequest);
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await userLockService.LockAsync(
            userId,
            cancellationToken);

        if (user is null)
        {
            return new(PasswordChangeStatus.InvalidSession);
        }

        var ownsSession = await context.AuthenticationSessions
            .AsNoTracking()
            .AnyAsync(
                session => session.Id == sessionId
                    && session.UserId == userId,
                cancellationToken);

        if (!ownsSession)
        {
            return new(PasswordChangeStatus.InvalidSession);
        }

        var session = await sessionLockService.LockAsync(
            sessionId,
            cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        if (session is null
            || session.UserId != userId
            || session.CreatedAtUtc > now
            || !session.IsActive(now))
        {
            return new(PasswordChangeStatus.InvalidSession);
        }

        if (await administrativeLockService.IsLockedAsync(
                userId,
                cancellationToken)
            || await userManager.IsLockedOutAsync(user))
        {
            return new(PasswordChangeStatus.AccountLocked);
        }

        if (!await signInManager.CanSignInAsync(user)
            || await userManager.GetTwoFactorEnabledAsync(user))
        {
            return new(PasswordChangeStatus.InvalidSession);
        }

        if (!await userManager.HasPasswordAsync(user))
        {
            return new(PasswordChangeStatus.PasswordUnavailable);
        }

        var verification =
            await signInManager.CheckPasswordSignInAsync(
                user,
                request.CurrentPassword,
                lockoutOnFailure: true);

        if (verification.IsLockedOut)
        {
            await revocationService
                .RevokeAllWithinTransactionAsync(
                    userId,
                    SessionRevocationReason.AccountLocked,
                    cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return new(PasswordChangeStatus.AccountLocked);
        }

        if (!verification.Succeeded)
        {
            await transaction.CommitAsync(cancellationToken);

            return new(PasswordChangeStatus.InvalidCredentials);
        }

        if (string.Equals(
                request.CurrentPassword,
                request.NewPassword,
                StringComparison.Ordinal))
        {
            await transaction.CommitAsync(cancellationToken);

            return new(PasswordChangeStatus.PasswordRejected);
        }

        var result = await userManager.ChangePasswordAsync(
            user,
            request.CurrentPassword,
            request.NewPassword);

        if (!result.Succeeded)
        {
            await transaction.RollbackAsync(cancellationToken);

            context.ChangeTracker.Clear();

            if (result.Errors.Any(error =>
                    error.Code == "ConcurrencyFailure"))
            {
                throw new InvalidOperationException(
                    "Password change concurrency failure.");
            }

            return new(PasswordChangeStatus.PasswordRejected);
        }

        await revocationService
            .RevokeAllWithinTransactionAsync(
                userId,
                SessionRevocationReason.PasswordChanged,
                cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new(PasswordChangeStatus.Succeeded);
    }
}
