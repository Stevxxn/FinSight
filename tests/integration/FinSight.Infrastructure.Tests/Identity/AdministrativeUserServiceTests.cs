using FinSight.Application.Administration.Contracts;
using FinSight.Application.Administration.Interfaces;
using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Identity.Services;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AdministrativeUserServiceTests(
    PostgreSqlFixture fixture)
    : IntegrationTestBase(fixture)
{
    private const string Reason =
        "Administrative integration test.";

    private async Task<Guid> CreateUserAsync(
        bool administrator = false,
        bool emailConfirmed = true)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        await scope.ServiceProvider
            .GetRequiredService<IdentityInitializer>()
            .InitializeAsync();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var email = $"{Guid.NewGuid():N}@example.test";

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Email = email,
            UserName = email,
            EmailConfirmed = emailConfirmed,
            LockoutEnabled = true
        };

        Assert.True((await manager.CreateAsync(user)).Succeeded);

        Assert.True((await manager.AddToRoleAsync(
            user, ApplicationRoles.User)).Succeeded);

        if (administrator)
        {
            Assert.True((await manager.AddToRoleAsync(
                user, ApplicationRoles.Admin)).Succeeded);
        }

        return user.Id;
    }

    private async Task<Guid> CreateSessionAsync(Guid userId)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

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

        var service = scope.ServiceProvider
            .GetRequiredService<AuthenticationSessionService>();

        var result = await service.CreateAsync(
            profile,
            "127.0.0.1",
            "FinSight Integration Tests");

        Assert.True(result.Succeeded);
        Assert.NotNull(result.SessionId);

        return result.SessionId.Value;
    }

    private async Task<T> ExecuteAsync<T>(
        Func<IAdministrativeUserService, Task<T>> operation)
    {
        await using var provider =
            IdentityServiceFactory.Create(Fixture);

        await using var scope = provider.CreateAsyncScope();

        var service = scope.ServiceProvider
            .GetRequiredService<IAdministrativeUserService>();

        return await operation(service);
    }

    private async Task<(Guid ActorId, Guid SessionId, Guid TargetId)>
        CreateScenarioAsync()
    {
        var actor = await CreateUserAsync(administrator: true);
        var session = await CreateSessionAsync(actor);
        var target = await CreateUserAsync();

        return (actor, session, target);
    }

    private static LockUserRequest IndefiniteLock(
        string? reason = Reason)
    {
        return new LockUserRequest
        {
            Reason = reason,
            IsIndefinite = true
        };
    }

    private static AdministrativeReasonRequest ReasonRequest()
    {
        return new AdministrativeReasonRequest
        {
            Reason = Reason
        };
    }

    [Fact]
    public async Task GetUsers_ShouldReturnPaginatedResults()
    {
        await CreateUserAsync();
        await CreateUserAsync();
        await CreateUserAsync();

        var first = await ExecuteAsync(service =>
            service.GetUsersAsync(1, 2, null));

        var second = await ExecuteAsync(service =>
            service.GetUsersAsync(2, 2, null));

        Assert.Equal(3, first.TotalCount);
        Assert.Equal(2, first.Items.Count);
        Assert.Single(second.Items);

        Assert.DoesNotContain(first.Items, user =>
            user.Id == second.Items[0].Id);
    }

    [Fact]
    public async Task GetUsers_ShouldSearchWithoutCaseSensitivity()
    {
        var userId = await CreateUserAsync();

        var user = await ExecuteAsync(service =>
            service.GetUserAsync(userId));

        Assert.NotNull(user);

        var result = await ExecuteAsync(service =>
            service.GetUsersAsync(
                1, 20, user.Email!.ToUpperInvariant()));

        Assert.Equal(userId, Assert.Single(result.Items).Id);
    }

    [Fact]
    public async Task GetUser_ShouldReturnAdministratorRoles()
    {
        var userId = await CreateUserAsync(administrator: true);

        var result = await ExecuteAsync(service =>
            service.GetUserAsync(userId));

        Assert.NotNull(result);
        Assert.Contains(ApplicationRoles.User, result.Roles);
        Assert.Contains(ApplicationRoles.Admin, result.Roles);
    }

    [Fact]
    public async Task GetUser_ShouldReturnNullForUnknownAccount()
    {
        var result = await ExecuteAsync(service =>
            service.GetUserAsync(Guid.NewGuid()));

        Assert.Null(result);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    [InlineData(int.MaxValue, 100)]
    public async Task GetUsers_ShouldRejectInvalidPagination(
        int page,
        int pageSize)
    {
        await Assert.ThrowsAsync<ArgumentException>(() =>
            ExecuteAsync(service =>
                service.GetUsersAsync(page, pageSize, null)));
    }

    [Fact]
    public async Task Lock_ShouldPersistIndefiniteLockAndAudit()
    {
        var scenario = await CreateScenarioAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                IndefiniteLock("  " + Reason + "  ")));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            result.Status);

        await using var context = CreateDbContext();

        var accountLock =
            await context.AdministrativeLocks.SingleAsync();

        Assert.Equal(scenario.TargetId, accountLock.UserId);
        Assert.Equal(scenario.ActorId, accountLock.LockedByUserId);
        Assert.True(accountLock.IsIndefinite);
        Assert.Null(accountLock.LockedUntilUtc);
        Assert.Equal(Reason, accountLock.Reason);

        var audit =
            await context.AdministrativeAuditEntries.SingleAsync();

        Assert.Equal(scenario.ActorId, audit.ActorUserId);
        Assert.Equal(scenario.TargetId, audit.TargetUserId);
        Assert.Equal(AdministrativeSource.Api, audit.Source);
        Assert.Equal(Reason, audit.Reason);

        Assert.Equal(
            AdministrativeAction.AccountIndefinitelyLocked,
            audit.Action);
    }

    [Fact]
    public async Task Lock_ShouldPersistTemporaryLock()
    {
        var scenario = await CreateScenarioAsync();

        var expiration = DateTimeOffset.UtcNow.AddHours(2);

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                new LockUserRequest
                {
                    Reason = Reason,
                    IsIndefinite = false,
                    LockedUntilUtc = expiration
                }));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            result.Status);

        var user = await ExecuteAsync(service =>
            service.GetUserAsync(scenario.TargetId));

        Assert.NotNull(user);
        Assert.True(user.IsAdministrativelyLocked);
        Assert.False(user.IsIndefinitelyLocked);
        Assert.NotNull(user.AdministrativeLockUntilUtc);

        Assert.InRange(
            user.AdministrativeLockUntilUtc.Value,
            expiration.UtcDateTime.AddMilliseconds(-1),
            expiration.UtcDateTime.AddMilliseconds(1));
    }

    [Fact]
    public async Task Lock_ShouldRevokeAllTargetSessions()
    {
        var scenario = await CreateScenarioAsync();

        var first = await CreateSessionAsync(scenario.TargetId);
        var second = await CreateSessionAsync(scenario.TargetId);

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            result.Status);

        Assert.Equal(2, result.RevokedSessions);

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .Where(session => session.UserId == scenario.TargetId)
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.All(sessions, session =>
        {
            Assert.NotNull(session.RevokedAtUtc);

            Assert.Equal(
                SessionRevocationReason.AccountLocked,
                session.RevocationReason);
        });

        var tokens = await context.RefreshTokens
            .Where(token =>
                token.SessionId == first ||
                token.SessionId == second)
            .ToListAsync();

        Assert.Equal(2, tokens.Count);

        Assert.All(tokens, token =>
            Assert.NotNull(token.RevokedAtUtc));

        var actorSession = await context.AuthenticationSessions
            .SingleAsync(session =>
                session.Id == scenario.SessionId);

        Assert.Null(actorSession.RevokedAtUtc);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid\nReason")]
    public async Task Lock_ShouldRejectInvalidReason(string? reason)
    {
        var scenario = await CreateScenarioAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                IndefiniteLock(reason)));

        Assert.Equal(
            AdministrativeOperationStatus.InvalidRequest,
            result.Status);

        await using var context = CreateDbContext();

        Assert.Empty(await context.AdministrativeLocks.ToListAsync());

        Assert.Empty(
            await context.AdministrativeAuditEntries.ToListAsync());
    }

    [Fact]
    public async Task Lock_ShouldRejectPastExpiration()
    {
        var scenario = await CreateScenarioAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                new LockUserRequest
                {
                    Reason = Reason,
                    LockedUntilUtc =
                        DateTimeOffset.UtcNow.AddHours(-1)
                }));

        Assert.Equal(
            AdministrativeOperationStatus.InvalidRequest,
            result.Status);
    }

    [Fact]
    public async Task Lock_ShouldRejectDuplicateActiveLock()
    {
        var scenario = await CreateScenarioAsync();

        var first = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                IndefiniteLock()));

        var second = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            first.Status);

        Assert.Equal(
            AdministrativeOperationStatus.AlreadyLocked,
            second.Status);

        await using var context = CreateDbContext();

        Assert.Equal(
            1, await context.AdministrativeAuditEntries.CountAsync());
    }

    [Fact]
    public async Task Lock_ShouldRejectRegularUser()
    {
        var actor = await CreateUserAsync();
        var session = await CreateSessionAsync(actor);
        var target = await CreateUserAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                actor, session, target, IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.Forbidden,
            result.Status);
    }

    [Fact]
    public async Task Lock_ShouldRejectUnverifiedAdministrator()
    {
        var actor = await CreateUserAsync(
            administrator: true,
            emailConfirmed: false);

        var session = await CreateSessionAsync(actor);
        var target = await CreateUserAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                actor, session, target, IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.Forbidden,
            result.Status);
    }

    [Fact]
    public async Task Lock_ShouldRejectUnknownActorSession()
    {
        var scenario = await CreateScenarioAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                Guid.NewGuid(),
                scenario.TargetId,
                IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.InvalidActorSession,
            result.Status);
    }

    [Fact]
    public async Task Lock_ShouldRejectAnotherUsersSession()
    {
        var scenario = await CreateScenarioAsync();

        var foreignSession =
            await CreateSessionAsync(scenario.TargetId);

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                foreignSession,
                scenario.TargetId,
                IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.InvalidActorSession,
            result.Status);
    }

    [Fact]
    public async Task Lock_ShouldRejectUnknownTarget()
    {
        var scenario = await CreateScenarioAsync();

        var result = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                Guid.NewGuid(),
                IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.UserNotFound,
            result.Status);
    }

    [Fact]
    public async Task Operations_ShouldProtectAdministratorAccounts()
    {
        var scenario = await CreateScenarioAsync();

        var target = await CreateUserAsync(administrator: true);

        foreach (var targetId in new[] { target, scenario.ActorId })
        {
            var locked = await ExecuteAsync(service =>
                service.LockAsync(
                    scenario.ActorId,
                    scenario.SessionId,
                    targetId,
                    IndefiniteLock()));

            var unlocked = await ExecuteAsync(service =>
                service.UnlockAsync(
                    scenario.ActorId,
                    scenario.SessionId,
                    targetId,
                    ReasonRequest()));

            var revoked = await ExecuteAsync(service =>
                service.RevokeSessionsAsync(
                    scenario.ActorId,
                    scenario.SessionId,
                    targetId,
                    ReasonRequest()));

            Assert.Equal(
                AdministrativeOperationStatus.ProtectedAccount,
                locked.Status);

            Assert.Equal(
                AdministrativeOperationStatus.ProtectedAccount,
                unlocked.Status);

            Assert.Equal(
                AdministrativeOperationStatus.ProtectedAccount,
                revoked.Status);
        }

        await using var context = CreateDbContext();

        Assert.Empty(await context.AdministrativeLocks.ToListAsync());

        Assert.Empty(
            await context.AdministrativeAuditEntries.ToListAsync());
    }

    [Fact]
    public async Task Unlock_ShouldNotRestoreRevokedSessions()
    {
        var scenario = await CreateScenarioAsync();

        var targetSession =
            await CreateSessionAsync(scenario.TargetId);

        var locked = await ExecuteAsync(service =>
            service.LockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                IndefiniteLock()));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            locked.Status);

        var unlocked = await ExecuteAsync(service =>
            service.UnlockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                ReasonRequest()));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            unlocked.Status);

        await using var context = CreateDbContext();

        Assert.Empty(await context.AdministrativeLocks.ToListAsync());

        var session = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == targetSession);

        Assert.NotNull(session.RevokedAtUtc);

        var token = await context.RefreshTokens
            .SingleAsync(item => item.SessionId == targetSession);

        Assert.NotNull(token.RevokedAtUtc);

        Assert.Equal(
            2, await context.AdministrativeAuditEntries.CountAsync());

        Assert.True(
            await context.AdministrativeAuditEntries.AnyAsync(
                entry => entry.Action ==
                    AdministrativeAction.AccountUnlocked));
    }

    [Fact]
    public async Task Unlock_ShouldRejectUnlockedAccount()
    {
        var scenario = await CreateScenarioAsync();

        var result = await ExecuteAsync(service =>
            service.UnlockAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                ReasonRequest()));

        Assert.Equal(
            AdministrativeOperationStatus.NotLocked,
            result.Status);
    }

    [Fact]
    public async Task RevokeSessions_ShouldNotLockAccount()
    {
        var scenario = await CreateScenarioAsync();

        var targetSession =
            await CreateSessionAsync(scenario.TargetId);

        var result = await ExecuteAsync(service =>
            service.RevokeSessionsAsync(
                scenario.ActorId,
                scenario.SessionId,
                scenario.TargetId,
                ReasonRequest()));

        Assert.Equal(
            AdministrativeOperationStatus.Succeeded,
            result.Status);

        Assert.Equal(1, result.RevokedSessions);

        await using var context = CreateDbContext();

        Assert.Empty(await context.AdministrativeLocks.ToListAsync());

        var session = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == targetSession);

        Assert.NotNull(session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.AdministratorRevocation,
            session.RevocationReason);

        var audit =
            await context.AdministrativeAuditEntries.SingleAsync();

        Assert.Equal(
            AdministrativeAction.SessionsRevoked,
            audit.Action);
    }

    [Fact]
    public async Task Lock_ConcurrentRequests_ShouldSucceedOnlyOnce()
    {
        var scenario = await CreateScenarioAsync();

        Task<AdministrativeOperationResult> LockAsync()
        {
            return ExecuteAsync(service =>
                service.LockAsync(
                    scenario.ActorId,
                    scenario.SessionId,
                    scenario.TargetId,
                    IndefiniteLock()));
        }

        var results = await Task.WhenAll(
            LockAsync(),
            LockAsync());

        Assert.Single(results, result =>
            result.Status ==
                AdministrativeOperationStatus.Succeeded);

        Assert.Single(results, result =>
            result.Status ==
                AdministrativeOperationStatus.AlreadyLocked);

        await using var context = CreateDbContext();

        Assert.Equal(
            1, await context.AdministrativeLocks.CountAsync());

        Assert.Equal(
            1, await context.AdministrativeAuditEntries.CountAsync());
    }

    [Fact]
    public async Task Lock_WhenAuditFails_ShouldRollbackEverything()
    {
        var scenario = await CreateScenarioAsync();

        var targetSession =
            await CreateSessionAsync(scenario.TargetId);

        await using var context = CreateDbContext();

        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE administrative_audit
            ADD CONSTRAINT ck_test_admin_lock_audit_failure
            CHECK (action <> 3);
            """);

        try
        {
            await Assert.ThrowsAsync<DbUpdateException>(() =>
                ExecuteAsync(service =>
                    service.LockAsync(
                        scenario.ActorId,
                        scenario.SessionId,
                        scenario.TargetId,
                        IndefiniteLock())));

            Assert.Empty(
                await context.AdministrativeLocks.ToListAsync());

            Assert.Empty(
                await context.AdministrativeAuditEntries.ToListAsync());

            var session = await context.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == targetSession);

            Assert.Null(session.RevokedAtUtc);

            var token = await context.RefreshTokens
                .AsNoTracking()
                .SingleAsync(item => item.SessionId == targetSession);

            Assert.Null(token.RevokedAtUtc);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE administrative_audit
                DROP CONSTRAINT IF EXISTS
                    ck_test_admin_lock_audit_failure;
                """);
        }
    }
}
