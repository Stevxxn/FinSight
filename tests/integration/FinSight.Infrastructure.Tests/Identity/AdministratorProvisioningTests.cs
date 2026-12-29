using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity.Services;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Application.Authentication.Interfaces;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AdministratorProvisioningTests(
    PostgreSqlFixture fixture)
    : IntegrationTestBase(fixture)
{
    private async Task<Guid> CreateAccountAsync(
        bool emailConfirmed = true,
        bool locked = false,
        bool administrator = false)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        var initializer = scope.ServiceProvider
            .GetRequiredService<IdentityInitializer>();

        await initializer.InitializeAsync();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"{Guid.NewGuid():N}@example.com";

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            UserName = email,
            EmailConfirmed = emailConfirmed,
            LockoutEnabled = true,
            LockoutEnd = locked
                ? DateTimeOffset.UtcNow.AddHours(1)
                : null
        };

        var creation = await manager.CreateAsync(user);

        Assert.True(creation.Succeeded);

        var assignment = await manager.AddToRoleAsync(
            user,
            ApplicationRoles.User);

        Assert.True(assignment.Succeeded);

        if (administrator)
        {
            var adminAssignment =
                await manager.AddToRoleAsync(
                    user,
                    ApplicationRoles.Admin);

            Assert.True(adminAssignment.Succeeded);
        }

        return user.Id;
    }

    private const string PromotionReason =
        "Integration test administrator provisioning.";

    private async Task<AdministratorPromotionResult> PromoteAsync(
        Guid userId,
        string reason = PromotionReason)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        var service = scope.ServiceProvider
            .GetRequiredService<AdministratorProvisioningService>();

        return await service.PromoteAsync(userId, reason);
    }

    private async Task AssertAdministratorAsync(
        Guid userId,
        bool expected)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = await manager.FindByIdAsync(
            userId.ToString());

        Assert.NotNull(user);

        Assert.Equal(
            expected,
            await manager.IsInRoleAsync(
                user,
                ApplicationRoles.Admin));

        Assert.True(
            await manager.IsInRoleAsync(
                user,
                ApplicationRoles.User));
    }

    private async Task<Guid> CreateSessionAsync(Guid userId)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var sessionService = scope.ServiceProvider
            .GetRequiredService<AuthenticationSessionService>();

        var user = await manager.FindByIdAsync(
            userId.ToString());

        Assert.NotNull(user);

        var roles = await manager.GetRolesAsync(user);

        var profile = new AuthenticatedUser(
            user.Id,
            user.Email!,
            user.EmailConfirmed,
            user.CreatedAtUtc,
            roles.ToArray());

        var result = await sessionService.CreateAsync(
            profile,
            "127.0.0.1",
            "FinSight Integration Tests");

        Assert.True(result.Succeeded);

        Assert.NotNull(result.SessionId);

        return result.SessionId.Value;
    }

    [Fact]
    public async Task Promote_ShouldGrantAdministratorRole()
    {
        var userId = await CreateAccountAsync();

        var result = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            result);

        await AssertAdministratorAsync(userId, true);
    }

    [Fact]
    public async Task Promote_ShouldCreateAuditEntry()
    {
        var userId = await CreateAccountAsync();

        await PromoteAsync(userId);

        await using var context = CreateDbContext();

        var entry = await context.AdministrativeAuditEntries
            .SingleAsync();

        Assert.Equal(userId, entry.TargetUserId);

        Assert.Null(entry.ActorUserId);

        Assert.Equal(
            AdministrativeAction.AdministratorPromoted,
            entry.Action);

        Assert.Equal(
            AdministrativeSource.CommandLine,
            entry.Source);

        Assert.Equal(PromotionReason, entry.Reason);
    }

    [Fact]
    public async Task Promote_ShouldRejectUnverifiedEmail()
    {
        var userId = await CreateAccountAsync(
            emailConfirmed: false);

        var result = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.EmailNotConfirmed,
            result);

        await AssertAdministratorAsync(userId, false);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeAuditEntries
                .ToListAsync());
    }

    [Fact]
    public async Task Promote_ShouldRejectLockedAccount()
    {
        var userId = await CreateAccountAsync(
            locked: true);

        var result = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.AccountLocked,
            result);

        await AssertAdministratorAsync(userId, false);
    }

    [Fact]
    public async Task Promote_ShouldRejectUnknownAccount()
    {
        var result = await PromoteAsync(Guid.NewGuid());

        Assert.Equal(
            AdministratorPromotionResult.UserNotFound,
            result);
    }

    [Fact]
    public async Task Promote_ShouldRejectEmptyIdentifier()
    {
        var result = await PromoteAsync(Guid.Empty);

        Assert.Equal(
            AdministratorPromotionResult.InvalidAccount,
            result);
    }

    [Fact]
    public async Task Promote_ShouldBeIdempotent()
    {
        var userId = await CreateAccountAsync();

        var first = await PromoteAsync(userId);

        var second = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            first);

        Assert.Equal(
            AdministratorPromotionResult.AlreadyAdministrator,
            second);

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AdministrativeAuditEntries
                .CountAsync());
    }

    [Fact]
    public async Task Promote_ShouldRejectAdministrativeLock()
    {
        var administratorId = await CreateAccountAsync(
            administrator: true);

        var userId = await CreateAccountAsync();

        await using (var context = CreateDbContext())
        {
            context.AdministrativeLocks.Add(
                new AdministrativeLock(
                    userId,
                    administratorId,
                    DateTime.UtcNow,
                    null,
                    "Integration test administrative lock."));

            await context.SaveChangesAsync();
        }

        var result = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.AccountLocked,
            result);

        await AssertAdministratorAsync(userId, false);
    }

    [Fact]
    public async Task Promote_ConcurrentRequests_ShouldPromoteOnlyOnce()
    {
        var userId = await CreateAccountAsync();

        var results = await Task.WhenAll(
            PromoteAsync(userId),
            PromoteAsync(userId));

        Assert.Single(results, result =>
            result == AdministratorPromotionResult.Promoted);

        Assert.Single(results, result =>
            result == AdministratorPromotionResult.AlreadyAdministrator);

        await AssertAdministratorAsync(userId, true);

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AdministrativeAuditEntries
                .CountAsync());
    }

    [Fact]
    public async Task Promote_ShouldRevokeAllExistingSessions()
    {
        var userId = await CreateAccountAsync();

        await CreateSessionAsync(userId);
        await CreateSessionAsync(userId);
        await CreateSessionAsync(userId);

        var result = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            result);

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .Where(session => session.UserId == userId)
            .ToListAsync();

        Assert.Equal(3, sessions.Count);

        Assert.All(sessions, session =>
        {
            Assert.NotNull(session.RevokedAtUtc);

            Assert.Equal(
                SessionRevocationReason.AdministratorRevocation,
                session.RevocationReason);
        });
    }

    [Fact]
    public async Task Promote_ShouldRevokeAllRefreshTokens()
    {
        var userId = await CreateAccountAsync();

        var firstSessionId = await CreateSessionAsync(userId);

        var secondSessionId = await CreateSessionAsync(userId);

        var result = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            result);

        await using var context = CreateDbContext();

        var tokens = await context.RefreshTokens
            .Where(token =>
                token.SessionId == firstSessionId
                || token.SessionId == secondSessionId)
            .ToListAsync();

        Assert.Equal(2, tokens.Count);

        Assert.All(tokens, token =>
            Assert.NotNull(token.RevokedAtUtc));
    }

    [Fact]
    public async Task Promote_ShouldNotRevokeOtherUserSessions()
    {
        var targetUserId = await CreateAccountAsync();

        var otherUserId = await CreateAccountAsync();

        var targetSessionId =
            await CreateSessionAsync(targetUserId);

        var otherSessionId =
            await CreateSessionAsync(otherUserId);

        var result = await PromoteAsync(targetUserId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            result);

        await using var context = CreateDbContext();

        var targetSession = await context.AuthenticationSessions
            .SingleAsync(session =>
                session.Id == targetSessionId);

        var otherSession = await context.AuthenticationSessions
            .SingleAsync(session =>
                session.Id == otherSessionId);

        Assert.NotNull(targetSession.RevokedAtUtc);

        Assert.Null(otherSession.RevokedAtUtc);

        var otherToken = await context.RefreshTokens
            .SingleAsync(token =>
                token.SessionId == otherSessionId);

        Assert.Null(otherToken.RevokedAtUtc);
    }

    [Fact]
    public async Task Promote_WhenAlreadyAdministrator_ShouldPreserveNewSessions()
    {
        var userId = await CreateAccountAsync();

        var firstResult = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            firstResult);

        var sessionId = await CreateSessionAsync(userId);

        var secondResult = await PromoteAsync(userId);

        Assert.Equal(
            AdministratorPromotionResult.AlreadyAdministrator,
            secondResult);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == sessionId);

        Assert.Null(session.RevokedAtUtc);

        Assert.Equal(
            1,
            await context.AdministrativeAuditEntries.CountAsync());
    }

    [Fact]
    public async Task Promote_WhenAuditFails_ShouldRollbackEntireOperation()
    {
        var userId = await CreateAccountAsync();

        var sessionId = await CreateSessionAsync(userId);

        await using var context = CreateDbContext();

        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE administrative_audit
            ADD CONSTRAINT ck_test_promotion_audit_failure
            CHECK (action <> 1);
            """);

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => PromoteAsync(userId));

            await AssertAdministratorAsync(userId, false);

            var session = await context.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == sessionId);

            Assert.Null(session.RevokedAtUtc);

            var token = await context.RefreshTokens
                .AsNoTracking()
                .SingleAsync(item => item.SessionId == sessionId);

            Assert.Null(token.RevokedAtUtc);

            Assert.Empty(
                await context.AdministrativeAuditEntries
                    .AsNoTracking()
                    .ToListAsync());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE administrative_audit
                DROP CONSTRAINT IF EXISTS
                    ck_test_promotion_audit_failure;
                """);
        }
    }

    [Fact]
    public async Task Promote_WhenSessionRevocationFails_ShouldRollbackRoleAssignment()
    {
        var userId = await CreateAccountAsync();

        var sessionId = await CreateSessionAsync(userId);

        await using var context = CreateDbContext();

        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE auth_sessions
            ADD CONSTRAINT ck_test_promotion_revocation_failure
            CHECK (revoked_at_utc IS NULL);
            """);

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(
                () => PromoteAsync(userId));

            await AssertAdministratorAsync(userId, false);

            var session = await context.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == sessionId);

            Assert.Null(session.RevokedAtUtc);

            var token = await context.RefreshTokens
                .AsNoTracking()
                .SingleAsync(item => item.SessionId == sessionId);

            Assert.Null(token.RevokedAtUtc);

            Assert.Empty(
                await context.AdministrativeAuditEntries
                    .AsNoTracking()
                    .ToListAsync());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE auth_sessions
                DROP CONSTRAINT IF EXISTS
                    ck_test_promotion_revocation_failure;
                """);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid\nReason")]
    [InlineData("Invalid\tReason")]
    public async Task Promote_ShouldRejectInvalidReason(
        string reason)
    {
        var userId = await CreateAccountAsync();

        var result = await PromoteAsync(userId, reason);

        Assert.Equal(
            AdministratorPromotionResult.InvalidReason,
            result);

        await AssertAdministratorAsync(userId, false);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeAuditEntries
                .ToListAsync());
    }

    [Fact]
    public async Task Promote_ShouldRejectExcessiveReasonLength()
    {
        var userId = await CreateAccountAsync();

        var reason = new string(
            'A',
            AdministrativeAuditEntry.MaximumReasonLength + 1);

        var result = await PromoteAsync(userId, reason);

        Assert.Equal(
            AdministratorPromotionResult.InvalidReason,
            result);

        await AssertAdministratorAsync(userId, false);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeAuditEntries
                .ToListAsync());
    }

    [Fact]
    public async Task Promote_ShouldPersistNormalizedReason()
    {
        var userId = await CreateAccountAsync();

        var result = await PromoteAsync(
            userId,
            "  Initial administrator provisioning.  ");

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            result);

        await using var context = CreateDbContext();

        var entry = await context.AdministrativeAuditEntries
            .SingleAsync();

        Assert.Equal(
            "Initial administrator provisioning.",
            entry.Reason);
    }

    [Fact]
    public async Task Promote_ConcurrentLogin_ShouldPreserveSessionSecurity()
    {
        var userId = await CreateAccountAsync();

        const string password = "FinSight!Integration2027#";

        string email;

        await using (var provider =
            IdentityServiceFactory.Create(Fixture))
        {
            await using var scope = provider.CreateAsyncScope();

            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByIdAsync(
                userId.ToString());

            Assert.NotNull(user);

            email = user.Email!;

            var passwordResult = await manager.AddPasswordAsync(
                user,
                password);

            Assert.True(passwordResult.Succeeded);
        }

        async Task<AuthenticationResult> LoginAsync()
        {
            await using var provider =
                IdentityServiceFactory.Create(Fixture);

            await using var scope = provider.CreateAsyncScope();

            var authentication = scope.ServiceProvider
                .GetRequiredService<IAuthenticationService>();

            return await authentication.LoginAsync(
                new LoginRequest
                {
                    Email = email,
                    Password = password
                });
        }

        var loginTask = LoginAsync();

        var promotionTask = PromoteAsync(userId);

        await Task.WhenAll(loginTask, promotionTask);

        var login = await loginTask;

        var promotion = await promotionTask;

        Assert.True(login.Succeeded);

        Assert.NotNull(login.User);

        Assert.NotNull(login.SessionId);

        Assert.Equal(
            AdministratorPromotionResult.Promoted,
            promotion);

        await AssertAdministratorAsync(userId, true);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == login.SessionId);

        var token = await context.RefreshTokens
            .SingleAsync(item => item.SessionId == session.Id);

        if (login.User.Roles.Contains(ApplicationRoles.Admin))
        {
            Assert.Null(session.RevokedAtUtc);

            Assert.Null(token.RevokedAtUtc);
        }
        else
        {
            Assert.NotNull(session.RevokedAtUtc);

            Assert.NotNull(token.RevokedAtUtc);

            Assert.Equal(
                SessionRevocationReason.AdministratorRevocation,
                session.RevocationReason);
        }

        Assert.Equal(
            1,
            await context.AdministrativeAuditEntries.CountAsync());
    }
}
