
using System.ComponentModel.DataAnnotations;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Sessions;
namespace FinSight.Infrastructure.Identity.Services;

public sealed class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    FinSightDbContext context,
    AuthenticationSessionService sessionService,
    UserLockService userLockService,
    AdministrativeLockService administrativeLockService,
    SessionRevocationService revocationService)
    : IAuthenticationService
{
    public async Task<AuthenticationResult> RegisterAsync(
        RegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsValidEmail(request.Email)
            || string.IsNullOrEmpty(request.Password)
            || request.Password.Length is < 15 or > 128)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRegistration,
                "Invalid email or password.");
        }

        var email = request.Email.Trim();

        if (await userManager.FindByEmailAsync(email) is not null)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.DuplicateEmail);
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                Email = email,
                UserName = email,
                EmailConfirmed = false,
                LockoutEnabled = true
            };

            var creation = await userManager.CreateAsync(
                user,
                request.Password);

            if (!creation.Succeeded)
            {
                await transaction.RollbackAsync(
                    cancellationToken);

                if (creation.Errors.Any(error =>
                    error.Code is "DuplicateEmail"
                        or "DuplicateUserName"))
                {
                    return AuthenticationResult.Failure(
                        AuthenticationError.DuplicateEmail);
                }

                return AuthenticationResult.Failure(
                    AuthenticationError.InvalidRegistration,
                    creation.Errors
                        .Select(error => error.Code)
                        .ToArray());
            }

            var assignment = await userManager.AddToRoleAsync(
                user,
                ApplicationRoles.User);

            if (!assignment.Succeeded)
            {
                throw new InvalidOperationException(
                    "Default role assignment failed.");
            }

            var profile = await CreateProfileAsync(user);

            await transaction.CommitAsync(cancellationToken);

            return AuthenticationResult.Registered(profile);
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "EmailIndex" or "UserNameIndex"
            })
        {
            await transaction.RollbackAsync(cancellationToken);

            context.ChangeTracker.Clear();

            return AuthenticationResult.Failure(
                AuthenticationError.DuplicateEmail);
        }
    }

    public async Task<AuthenticationResult> LoginAsync(
        LoginRequest request,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!IsValidEmail(request.Email)
            || string.IsNullOrEmpty(request.Password)
            || request.Password.Length > 128)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidCredentials);
        }

        var candidate = await userManager.FindByEmailAsync(
            request.Email.Trim());

        if (candidate is null)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidCredentials);
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        var user = await userLockService.LockAsync(
            candidate.Id,
            cancellationToken);

        if (user is null
            || user.NormalizedEmail !=
                userManager.NormalizeEmail(request.Email.Trim()))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidCredentials);
        }

        if (await administrativeLockService.IsLockedAsync(
            user.Id,
            cancellationToken))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.AccountLocked);
        }

        var signIn = await signInManager.CheckPasswordSignInAsync(
            user,
            request.Password,
            lockoutOnFailure: true);

        if (signIn.IsLockedOut)
        {
            await revocationService.RevokeAllWithinTransactionAsync(
                user.Id,
                SessionRevocationReason.AccountLocked,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return AuthenticationResult.Failure(
                AuthenticationError.AccountLocked);
        }

        if (!signIn.Succeeded
            || await userManager.GetTwoFactorEnabledAsync(user))
        {
            await transaction.CommitAsync(cancellationToken);

            return AuthenticationResult.Failure(
                AuthenticationError.InvalidCredentials);
        }

        var profile = await CreateProfileAsync(user);

        var result = await sessionService.CreateAsync(
            profile,
            ipAddress,
            userAgent,
            cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }

    public async Task<AuthenticatedUser?> GetCurrentUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (userId == Guid.Empty)
        {
            return null;
        }

        var user = await userManager.FindByIdAsync(
            userId.ToString());

        return user is null
            ? null
            : await CreateProfileAsync(user);
    }

    private async Task<AuthenticatedUser> CreateProfileAsync(
        ApplicationUser user)
    {
        var roles = await userManager.GetRolesAsync(user);

        return new AuthenticatedUser(
            user.Id,
            user.Email ?? string.Empty,
            user.EmailConfirmed,
            user.CreatedAtUtc,
            roles.OrderBy(role => role).ToArray());
    }

    private static bool IsValidEmail(string? email)
    {
        return !string.IsNullOrWhiteSpace(email)
            && email.Length <= 254
            && new EmailAddressAttribute().IsValid(email.Trim());
    }
}
