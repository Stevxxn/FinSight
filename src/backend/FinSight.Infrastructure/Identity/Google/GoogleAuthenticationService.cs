using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Services;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using FinSight.Infrastructure.Identity.Administration;
namespace FinSight.Infrastructure.Identity.Google;

public sealed class GoogleAuthenticationService(
    IGoogleTokenValidator tokenValidator,
    GoogleChallengeService challengeService,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    FinSightDbContext context,
    AuthenticationSessionService sessionService,
    UserLockService userLockService,
    AdministrativeLockService administrativeLockService)
{
    private const string LoginProvider = "Google";

    public async Task<AuthenticationResult> LoginAsync(
        string idToken,
        string? browserBinding,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(browserBinding))
        {
            return InvalidCredentials();
        }

        var identity = await tokenValidator.ValidateAsync(
            idToken,
            cancellationToken);

        if (identity is null
            || !identity.EmailVerified
            || string.IsNullOrWhiteSpace(identity.Subject)
            || string.IsNullOrWhiteSpace(identity.Email)
            || string.IsNullOrWhiteSpace(identity.Nonce))
        {
            return InvalidCredentials();
        }

        var challengeConsumed =
            await challengeService.ConsumeAsync(
                identity.Nonce,
                browserBinding,
                cancellationToken);

        if (!challengeConsumed)
        {
            return InvalidCredentials();
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            var user = await userManager.FindByLoginAsync(
                LoginProvider,
                identity.Subject);

            if (user is null)
            {
                var existingUser =
                    await userManager.FindByEmailAsync(
                        identity.Email);

                // Never link accounts automatically by email.
                if (existingUser is not null)
                {
                    return AuthenticationResult.Failure(
                        AuthenticationError.DuplicateEmail);
                }

                user = new ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    Email = identity.Email,
                    UserName = identity.Email,
                    EmailConfirmed = false,
                    LockoutEnabled = true
                };

                var creation =
                    await userManager.CreateAsync(user);

                if (!creation.Succeeded)
                {
                    return InvalidCredentials();
                }

                var loginInfo = new UserLoginInfo(
                    LoginProvider,
                    identity.Subject,
                    LoginProvider);

                var loginAssignment =
                    await userManager.AddLoginAsync(
                        user,
                        loginInfo);

                if (!loginAssignment.Succeeded)
                {
                    return InvalidCredentials();
                }

                var roleAssignment =
                    await userManager.AddToRoleAsync(
                        user,
                        ApplicationRoles.User);

                if (!roleAssignment.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Default role assignment failed.");
                }
            }

            var lockedUser = await userLockService.LockAsync(
                user.Id,
                cancellationToken);

            if (lockedUser is null)
            {
                return InvalidCredentials();
            }

            user = lockedUser;

            if (await administrativeLockService.IsLockedAsync(
                user.Id,
                cancellationToken))
            {
                return AuthenticationResult.Failure(
                    AuthenticationError.AccountLocked);
            }

            if (await userManager.IsLockedOutAsync(user))
            {
                return AuthenticationResult.Failure(
                    AuthenticationError.AccountLocked);
            }

            if (!await signInManager.CanSignInAsync(user))
            {
                return InvalidCredentials();
            }

            if (await userManager.GetTwoFactorEnabledAsync(user))
            {
                // Do not bypass future MFA requirements.
                return InvalidCredentials();
            }

            var roles = await userManager.GetRolesAsync(user);

            if (roles.Count == 0
                || roles.Any(role =>
                    role != ApplicationRoles.User
                    && role != ApplicationRoles.Admin))
            {
                return InvalidCredentials();
            }

            var profile = new AuthenticatedUser(
                user.Id,
                user.Email ?? string.Empty,
                user.EmailConfirmed,
                user.CreatedAtUtc,
                roles.OrderBy(role => role).ToArray());

            var result = await sessionService.CreateAsync(
                profile,
                ipAddress,
                userAgent,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return result;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation
            })
        {
            await transaction.RollbackAsync(
                cancellationToken);

            context.ChangeTracker.Clear();

            return InvalidCredentials();
        }
    }

    private static AuthenticationResult InvalidCredentials()
    {
        return AuthenticationResult.Failure(
            AuthenticationError.InvalidCredentials);
    }
}
