using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Google;
using FinSight.Infrastructure.Identity.Maintenance;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class SecurityMaintenanceTests(
    PostgreSqlFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTime Now =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private SecurityMaintenanceService CreateService(
        FinSight.Infrastructure.Persistence.FinSightDbContext context,
        int batchSize = 100)
    {
        return new SecurityMaintenanceService(
            context,
            new SecurityMaintenanceSettings
            {
                BatchSize = batchSize,
                SessionRetentionDays = 30,
                SecurityEventRetentionDays = 90
            },
            new ManualTimeProvider(Now));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(29, false)]
    [InlineData(30, false)]
    [InlineData(59, false)]
    [InlineData(60, true)]
    [InlineData(61, true)]
    public async Task SessionRetention_IsRespected(
        int ageInDays,
        bool shouldDelete)
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();
        var session = new AuthenticationSession(
            user.Id, Now.AddDays(-ageInDays));

        var token = new RefreshToken(
            session,
            new RefreshTokenGenerator().Generate().TokenHash,
            session.CreatedAtUtc);

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);
        context.RefreshTokens.Add(token);

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(shouldDelete ? 1L : 0L,
            result.DeletedSessions);

        Assert.Equal(shouldDelete ? 1L : 0L,
            result.DeletedRefreshTokens);

        Assert.Equal(!shouldDelete,
            await context.AuthenticationSessions
                .AnyAsync(x => x.Id == session.Id));

        Assert.Equal(!shouldDelete,
            await context.RefreshTokens
                .AnyAsync(x => x.Id == token.Id));

        Assert.True(await context.Users
            .AnyAsync(x => x.Id == user.Id));
    }

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    [InlineData(31, true)]
    public async Task RevokedSessionRetention_IsRespected(
        int daysSinceRevocation,
        bool shouldDelete)
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();
        var revokedAt = Now.AddDays(-daysSinceRevocation);

        var session = new AuthenticationSession(
            user.Id, revokedAt.AddDays(-1));

        session.Revoke(
            SessionRevocationReason.UserLogout,
            revokedAt);

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(shouldDelete ? 1L : 0L,
            result.DeletedSessions);
    }

    [Fact]
    public async Task ExpiredSession_DeletesEntireTokenChain()
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();
        var createdAt = Now.AddDays(-70);
        var session = new AuthenticationSession(
            user.Id, createdAt);

        var generator = new RefreshTokenGenerator();

        var first = new RefreshToken(
            session, generator.Generate().TokenHash, createdAt);

        var second = new RefreshToken(
            session, generator.Generate().TokenHash,
            createdAt.AddDays(1));

        var third = new RefreshToken(
            session, generator.Generate().TokenHash,
            createdAt.AddDays(2));

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);
        context.RefreshTokens.AddRange(first, second, third);

        await context.SaveChangesAsync();

        first.Consume(second, createdAt.AddDays(1));
        second.Consume(third, createdAt.AddDays(2));

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(1L, result.DeletedSessions);
        Assert.Equal(3L, result.DeletedRefreshTokens);

        Assert.False(await context.RefreshTokens
            .AnyAsync(x => x.SessionId == session.Id));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    [InlineData(6, true)]
    public async Task GoogleChallengeRetention_IsRespected(
        int ageInMinutes,
        bool shouldDelete)
    {
        await using var context = CreateDbContext();

        var clock = new ManualTimeProvider(
            Now.AddMinutes(-ageInMinutes));

        var challengeService = new GoogleChallengeService(
            context, new RefreshTokenGenerator(), clock);

        await challengeService.CreateAsync();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(shouldDelete ? 1L : 0L,
            result.DeletedGoogleChallenges);

        Assert.Equal(shouldDelete ? 0 : 1,
            await context.GoogleAuthenticationChallenges.CountAsync());
    }

    [Theory]
    [InlineData(89, false)]
    [InlineData(90, true)]
    [InlineData(91, true)]
    public async Task SecurityEventRetention_IsRespected(
        int ageInDays,
        bool shouldDelete)
    {
        await using var context = CreateDbContext();

        context.AdministrativeSecurityEvents.Add(
            new AdministrativeSecurityEvent(
                null, null, "ListUsers", 401,
                Now.AddDays(-ageInDays)));

        await context.SaveChangesAsync();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(shouldDelete ? 1L : 0L,
            result.DeletedSecurityEvents);
    }

    [Fact]
    public async Task AdministrativeAudit_IsPreserved()
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();

        context.Users.Add(user);

        context.AdministrativeAuditEntries.Add(
            new AdministrativeAuditEntry(
                null,
                user.Id,
                AdministrativeAction.AdministratorPromoted,
                AdministrativeSource.CommandLine,
                Now.AddDays(-365),
                "Maintenance retention test"));

        await context.SaveChangesAsync();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(0L, result.TotalDeleted);
        Assert.Equal(1,
            await context.AdministrativeAuditEntries.CountAsync());
    }

    [Fact]
    public async Task BatchSize_IsRespected()
    {
        await using var context = CreateDbContext();

        for (var i = 0; i < 5; i++)
        {
            context.AdministrativeSecurityEvents.Add(
                new AdministrativeSecurityEvent(
                    null, null, "ListUsers", 401,
                    Now.AddDays(-100 - i)));
        }

        await context.SaveChangesAsync();

        var service = CreateService(context, batchSize: 2);

        Assert.Equal(2L,
            (await service.RunAsync()).DeletedSecurityEvents);

        Assert.Equal(2L,
            (await service.RunAsync()).DeletedSecurityEvents);

        Assert.Equal(1L,
            (await service.RunAsync()).DeletedSecurityEvents);

        Assert.Equal(0L,
            (await service.RunAsync()).TotalDeleted);
    }

    [Fact]
    public async Task EmptyDatabase_ReturnsZero()
    {
        await using var context = CreateDbContext();

        var result = await CreateService(context).RunAsync();

        Assert.Equal(0L, result.TotalDeleted);
    }


    [Fact]
    public async Task ConcurrentMaintenance_DoesNotDeleteTwice()
    {
        await using var setup = CreateDbContext();

        var user = TestDataFactory.CreateUser();
        var session = new AuthenticationSession(
            user.Id, Now.AddDays(-70));

        var token = new RefreshToken(
            session,
            new RefreshTokenGenerator().Generate().TokenHash,
            session.CreatedAtUtc);

        setup.Users.Add(user);
        setup.AuthenticationSessions.Add(session);
        setup.RefreshTokens.Add(token);

        await setup.SaveChangesAsync();

        await using var first = CreateDbContext();
        await using var second = CreateDbContext();

        var results = await Task.WhenAll(
            CreateService(first).RunAsync(),
            CreateService(second).RunAsync());

        Assert.Equal(1L, results.Sum(x => x.DeletedSessions));
        Assert.Equal(1L, results.Sum(x => x.DeletedRefreshTokens));

        Assert.False(await setup.AuthenticationSessions
            .AnyAsync(x => x.Id == session.Id));

        Assert.False(await setup.RefreshTokens
            .AnyAsync(x => x.SessionId == session.Id));
    }

    [Fact]
    public async Task LockedSession_IsSkipped()
    {
        await using var setup = CreateDbContext();

        var user = TestDataFactory.CreateUser();
        var session = new AuthenticationSession(
            user.Id, Now.AddDays(-70));

        setup.Users.Add(user);
        setup.AuthenticationSessions.Add(session);

        await setup.SaveChangesAsync();

        await using var lockingContext = CreateDbContext();
        await using var transaction =
            await lockingContext.Database.BeginTransactionAsync();

        await lockingContext.AuthenticationSessions
            .FromSqlInterpolated($"""
                SELECT *, xmin
                FROM auth_sessions
                WHERE id = {session.Id}
                FOR UPDATE
                """)
            .AsNoTracking()
            .ToListAsync();

        await using var maintenanceContext = CreateDbContext();

        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));

        var service = CreateService(maintenanceContext);

        var result = await service.RunAsync(timeout.Token);

        Assert.Equal(0L, result.DeletedSessions);

        await transaction.RollbackAsync();

        result = await service.RunAsync();

        Assert.Equal(1L, result.DeletedSessions);
    }

    [Fact]
    public async Task FailedDeletion_RollsBackEntireMaintenance()
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();
        var session = new AuthenticationSession(
            user.Id, Now.AddDays(-70));

        var token = new RefreshToken(
            session,
            new RefreshTokenGenerator().Generate().TokenHash,
            session.CreatedAtUtc);

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);
        context.RefreshTokens.Add(token);

        context.AdministrativeSecurityEvents.Add(
            new AdministrativeSecurityEvent(
                null, null, "ListUsers", 401,
                Now.AddDays(-100)));

        await context.SaveChangesAsync();

        var challengeService = new GoogleChallengeService(
            context,
            new RefreshTokenGenerator(),
            new ManualTimeProvider(Now.AddMinutes(-10)));

        await challengeService.CreateAsync();

        await context.Database.ExecuteSqlRawAsync("""
            CREATE FUNCTION test_maintenance_failure()
            RETURNS trigger
            LANGUAGE plpgsql
            AS $$
            BEGIN
                RAISE EXCEPTION 'Controlled maintenance failure';
            END;
            $$;
            """);

        try
        {
            await context.Database.ExecuteSqlRawAsync("""
                CREATE TRIGGER trg_test_maintenance_failure
                BEFORE DELETE ON auth_sessions
                FOR EACH ROW
                EXECUTE FUNCTION test_maintenance_failure();
                """);

            await Assert.ThrowsAsync<Npgsql.PostgresException>(
                () => CreateService(context).RunAsync());

            context.ChangeTracker.Clear();

            Assert.Equal(1,
                await context.AuthenticationSessions.CountAsync());

            Assert.Equal(1,
                await context.RefreshTokens.CountAsync());

            Assert.Equal(1,
                await context.GoogleAuthenticationChallenges.CountAsync());

            Assert.Equal(1,
                await context.AdministrativeSecurityEvents.CountAsync());
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync("""
                DROP TRIGGER IF EXISTS trg_test_maintenance_failure
                ON auth_sessions;
                """);

            await context.Database.ExecuteSqlRawAsync("""
                DROP FUNCTION IF EXISTS test_maintenance_failure();
                """);
        }

        var result = await CreateService(context).RunAsync();

        Assert.Equal(4L, result.TotalDeleted);
    }

    [Theory]
    [InlineData(0, 30, 90, 100)]
    [InlineData(1441, 30, 90, 100)]
    [InlineData(60, 0, 90, 100)]
    [InlineData(60, 30, 0, 100)]
    public void InvalidSettings_AreRejected(
        int interval,
        int sessionRetention,
        int eventRetention,
        int batchSize)
    {
        var settings = new SecurityMaintenanceSettings
        {
            IntervalMinutes = interval,
            SessionRetentionDays = sessionRetention,
            SecurityEventRetentionDays = eventRetention,
            BatchSize = batchSize
        };

        Assert.Throws<InvalidOperationException>(
            settings.Validate);
    }

    [Fact]
    public async Task CancelledMaintenance_PreservesData()
    {
        await using var context = CreateDbContext();

        context.AdministrativeSecurityEvents.Add(
            new AdministrativeSecurityEvent(
                null, null, "ListUsers", 401,
                Now.AddDays(-100)));

        await context.SaveChangesAsync();

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CreateService(context)
                .RunAsync(cancellation.Token));

        Assert.Equal(1,
            await context.AdministrativeSecurityEvents.CountAsync());
    }
}
