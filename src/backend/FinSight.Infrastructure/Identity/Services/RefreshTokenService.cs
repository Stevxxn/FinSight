
using System.Data;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using FinSight.Infrastructure.Identity.Administration;
namespace FinSight.Infrastructure.Identity.Services;

public sealed class RefreshTokenService(
    FinSightDbContext context,
    RefreshTokenGenerator tokenGenerator,
    IAccessTokenGenerator accessTokenGenerator,
    SessionLockService sessionLockService,
    SessionRevocationService revocationService,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    TimeProvider timeProvider,
    UserLockService userLockService,
    AdministrativeLockService administrativeLockService)
    : IRefreshTokenService
{
    public async Task<AuthenticationResult> RefreshAsync(
        string? rawRefreshToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!tokenGenerator.IsValidFormat(rawRefreshToken))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        var tokenHash = tokenGenerator.Hash(rawRefreshToken!);

        var sessionId = await context.RefreshTokens
            .AsNoTracking()
            .Where(token => token.TokenHash == tokenHash)
            .Select(token => (Guid?)token.SessionId)
            .SingleOrDefaultAsync(cancellationToken);

        if (!sessionId.HasValue)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var userId = await context.AuthenticationSessions
            .AsNoTracking()
            .Where(session => session.Id == sessionId.Value)
            .Select(session => (Guid?)session.UserId)
            .SingleOrDefaultAsync(cancellationToken);

        if (!userId.HasValue)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        var user = await userLockService.LockAsync(
            userId.Value,
            cancellationToken);

        if (user is null)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.UserNotFound);
        }

        var session = await sessionLockService.LockAsync(
            sessionId.Value,
            cancellationToken);

        if (session is null || session.UserId != user.Id)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        var token = await context.RefreshTokens
            .AsTracking()
            .SingleOrDefaultAsync(
                candidate =>
                    candidate.TokenHash == tokenHash
                    && candidate.SessionId == session.Id,
                cancellationToken);

        if (token is null)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        await context.Entry(token)
            .ReloadAsync(cancellationToken);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        now = now.AddTicks(-(now.Ticks % 10));

        if (now < session.LastActivityAtUtc
            || now < token.CreatedAtUtc)
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        if (session.IsRevoked())
        {
            return AuthenticationResult.Failure(
                AuthenticationError.SessionRevoked);
        }

        if (session.IsExpired(now))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.SessionExpired);
        }

        // Detect replay before checking individual token expiration.
        if (token.IsConsumed())
        {
            await revocationService.RevokeLockedSessionAsync(
                session,
                SessionRevocationReason.RefreshTokenReuse,
                now,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return AuthenticationResult.Failure(
                AuthenticationError.RefreshTokenReuse);
        }

        if (token.IsRevoked())
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidRefreshToken);
        }

        if (token.IsExpired(now))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.RefreshTokenExpired);
        }

        if (await userManager.IsLockedOutAsync(user)
            || await administrativeLockService.IsLockedAsync(
                user.Id,
                cancellationToken))
        {
            await revocationService.RevokeLockedSessionAsync(
                session,
                SessionRevocationReason.AccountLocked,
                now,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return AuthenticationResult.Failure(
                AuthenticationError.AccountLocked);
        }

        if (!await signInManager.CanSignInAsync(user)
            || await userManager.GetTwoFactorEnabledAsync(user))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidCredentials);
        }

        var roles = await userManager.GetRolesAsync(user);

        if (roles.Count == 0
            || roles.Any(role =>
                role != ApplicationRoles.User
                && role != ApplicationRoles.Admin))
        {
            return AuthenticationResult.Failure(
                AuthenticationError.InvalidCredentials);
        }

        var profile = new AuthenticatedUser(
            user.Id,
            user.Email ?? string.Empty,
            user.EmailConfirmed,
            user.CreatedAtUtc,
            roles.OrderBy(role => role).ToArray());

        var material = tokenGenerator.Generate();

        var replacement = new RefreshToken(
            session,
            material.TokenHash,
            now);

        var accessToken = accessTokenGenerator.Generate(
            user.Id,
            session.Id,
            session.ExpiresAtUtc,
            profile.Roles,
            now);

        session.RegisterActivity(now);

        context.RefreshTokens.Add(replacement);

        // Persist the replacement before referencing it.
        await context.SaveChangesAsync(cancellationToken);

        token.Consume(replacement, now);

        await context.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return AuthenticationResult.Authenticated(
            profile,
            accessToken,
            session.Id,
            material.RawToken,
            replacement.ExpiresAtUtc);
    }
}
