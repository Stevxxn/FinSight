
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthenticationSessionPersistenceTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public AuthenticationSessionPersistenceTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    // ==================================================
    // Test data helpers
    // ==================================================

    private async Task<Guid> CreateUserAsync()
    {
        var userId = Guid.NewGuid();
        var email = $"user-{userId:N}@example.test";

        var user = new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };

        await using var context = CreateDbContext();

        context.Users.Add(user);

        await context.SaveChangesAsync();

        return userId;
    }

    private async Task<AuthenticationSession> CreateSessionAsync(
        Guid userId,
        DateTime? createdAtUtc = null,
        string? ipAddress = null,
        string? userAgent = null)
    {
        var session = new AuthenticationSession(
            userId,
            createdAtUtc ?? CreatedAtUtc,
            ipAddress,
            userAgent);

        await using var context = CreateDbContext();

        context.AuthenticationSessions.Add(session);

        await context.SaveChangesAsync();

        return session;
    }

    // ==================================================
    // Session creation and persistence
    // ==================================================

    [Fact]
    public async Task Database_ShouldPersistAuthenticationSession()
    {
        var userId = await CreateUserAsync();

        var session =
            await CreateSessionAsync(userId);

        await using var context = CreateDbContext();

        var persisted = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(session.Id, persisted.Id);
        Assert.Equal(userId, persisted.UserId);

        Assert.Equal(
            CreatedAtUtc,
            persisted.CreatedAtUtc);

        Assert.Equal(
            CreatedAtUtc.AddDays(30),
            persisted.ExpiresAtUtc);

        Assert.Equal(
            CreatedAtUtc,
            persisted.LastActivityAtUtc);

        Assert.Null(persisted.RevokedAtUtc);
        Assert.Null(persisted.RevocationReason);

        Assert.True(
            persisted.IsActive(CreatedAtUtc));
    }

    [Fact]
    public async Task Database_ShouldPersistSessionMetadata()
    {
        var userId = await CreateUserAsync();

        var session = await CreateSessionAsync(
            userId,
            ipAddress: "2001:0db8:0:0:0:0:0:1",
            userAgent: "  FinSight Test Browser  ");

        await using var context = CreateDbContext();

        var persisted = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            "2001:db8::1",
            persisted.IpAddress);

        Assert.Equal(
            "FinSight Test Browser",
            persisted.UserAgent);
    }

    [Fact]
    public async Task Database_ShouldSupportNullSessionMetadata()
    {
        var userId = await CreateUserAsync();

        var session =
            await CreateSessionAsync(userId);

        await using var context = CreateDbContext();

        var persisted = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == session.Id);

        Assert.Null(persisted.IpAddress);
        Assert.Null(persisted.UserAgent);
    }

    [Fact]
    public async Task Database_ShouldPreserveUtcTimestamps()
    {
        var userId = await CreateUserAsync();

        // PostgreSQL supports microsecond precision.
        var timestamp =
            CreatedAtUtc.AddTicks(1234560);

        var session = await CreateSessionAsync(
            userId,
            createdAtUtc: timestamp);

        await using var context = CreateDbContext();

        var persisted = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            timestamp,
            persisted.CreatedAtUtc);

        Assert.Equal(
            timestamp,
            persisted.LastActivityAtUtc);

        Assert.Equal(
            timestamp.AddDays(30),
            persisted.ExpiresAtUtc);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.CreatedAtUtc.Kind);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.LastActivityAtUtc.Kind);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.ExpiresAtUtc.Kind);
    }

    // ==================================================
    // Session activity
    // ==================================================

    [Fact]
    public async Task Database_ShouldPersistSessionActivity()
    {
        var userId = await CreateUserAsync();

        var session =
            await CreateSessionAsync(userId);

        var activityAt =
            CreatedAtUtc.AddMinutes(15);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == session.Id);

            tracked.RegisterActivity(activityAt);

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persisted =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            activityAt,
            persisted.LastActivityAtUtc);

        Assert.True(
            persisted.IsActive(activityAt));
    }

    [Fact]
    public async Task Database_ShouldPreserveAbsoluteExpiration()
    {
        var userId = await CreateUserAsync();

        var session =
            await CreateSessionAsync(userId);

        var originalExpiration =
            session.ExpiresAtUtc;

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == session.Id);

            tracked.RegisterActivity(
                CreatedAtUtc.AddDays(20));

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persisted =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            originalExpiration,
            persisted.ExpiresAtUtc);

        Assert.Equal(
            CreatedAtUtc.AddDays(20),
            persisted.LastActivityAtUtc);
    }

    // ==================================================
    // Session revocation
    // ==================================================

    [Fact]
    public async Task Database_ShouldPersistSessionRevocation()
    {
        var userId = await CreateUserAsync();

        var session =
            await CreateSessionAsync(userId);

        var revokedAt =
            CreatedAtUtc.AddMinutes(30);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == session.Id);

            tracked.Revoke(
                SessionRevocationReason.UserLogout,
                revokedAt);

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persisted =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            revokedAt,
            persisted.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            persisted.RevocationReason);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.RevokedAtUtc!.Value.Kind);

        Assert.True(persisted.IsRevoked());
        Assert.False(persisted.IsActive(revokedAt));
    }

    [Fact]
    public async Task Database_ShouldPreserveOriginalRevocation()
    {
        var userId = await CreateUserAsync();

        var session =
            await CreateSessionAsync(userId);

        var originalRevocation =
            CreatedAtUtc.AddMinutes(10);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == session.Id);

            tracked.Revoke(
                SessionRevocationReason.UserLogout,
                originalRevocation);

            await context.SaveChangesAsync();
        }

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == session.Id);

            tracked.Revoke(
                SessionRevocationReason.AdministratorRevocation,
                originalRevocation.AddMinutes(5));

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persisted =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            originalRevocation,
            persisted.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            persisted.RevocationReason);
    }

    // ==================================================
    // Multiple sessions and user isolation
    // ==================================================

    [Fact]
    public async Task Database_ShouldSupportMultipleSessionsPerUser()
    {
        var userId = await CreateUserAsync();

        var firstSession = await CreateSessionAsync(
            userId,
            userAgent: "Desktop Browser");

        var secondSession = await CreateSessionAsync(
            userId,
            userAgent: "Mobile Browser");

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .AsNoTracking()
            .Where(item => item.UserId == userId)
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.Contains(
            sessions,
            item => item.Id == firstSession.Id);

        Assert.Contains(
            sessions,
            item => item.Id == secondSession.Id);

        Assert.NotEqual(
            firstSession.Id,
            secondSession.Id);
    }

    [Fact]
    public async Task Database_ShouldRevokeSessionsIndependently()
    {
        var userId = await CreateUserAsync();

        var firstSession =
            await CreateSessionAsync(userId);

        var secondSession =
            await CreateSessionAsync(userId);

        var revokedAt =
            CreatedAtUtc.AddMinutes(10);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == firstSession.Id);

            tracked.Revoke(
                SessionRevocationReason.UserSessionRevocation,
                revokedAt);

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persistedFirst =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == firstSession.Id);

        var persistedSecond =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == secondSession.Id);

        Assert.True(persistedFirst.IsRevoked());
        Assert.False(persistedFirst.IsActive(revokedAt));

        Assert.False(persistedSecond.IsRevoked());
        Assert.True(persistedSecond.IsActive(revokedAt));
    }

    [Fact]
    public async Task Database_ShouldQuerySessionsByUser()
    {
        var firstUserId = await CreateUserAsync();
        var secondUserId = await CreateUserAsync();

        var firstSession =
            await CreateSessionAsync(firstUserId);

        var secondSession =
            await CreateSessionAsync(firstUserId);

        var unrelatedSession =
            await CreateSessionAsync(secondUserId);

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .AsNoTracking()
            .Where(item => item.UserId == firstUserId)
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.All(sessions, item =>
            Assert.Equal(firstUserId, item.UserId));

        Assert.Contains(
            sessions,
            item => item.Id == firstSession.Id);

        Assert.Contains(
            sessions,
            item => item.Id == secondSession.Id);

        Assert.DoesNotContain(
            sessions,
            item => item.Id == unrelatedSession.Id);
    }

    [Fact]
    public async Task Database_ShouldQueryOnlyActiveSessions()
    {
        var userId = await CreateUserAsync();
        var otherUserId = await CreateUserAsync();

        var now = CreatedAtUtc.AddDays(10);

        var activeSession =
            await CreateSessionAsync(userId);

        var expiredSession = await CreateSessionAsync(
            userId,
            createdAtUtc: now.AddDays(-30));

        var revokedSession =
            await CreateSessionAsync(userId);

        var unrelatedSession =
            await CreateSessionAsync(otherUserId);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == revokedSession.Id);

            tracked.Revoke(
                SessionRevocationReason.UserLogout,
                now.AddMinutes(-1));

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var activeSessions =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .Where(item =>
                    item.UserId == userId &&
                    item.RevokedAtUtc == null &&
                    item.CreatedAtUtc <= now &&
                    item.ExpiresAtUtc > now)
                .ToListAsync();

        var persisted =
            Assert.Single(activeSessions);

        Assert.Equal(
            activeSession.Id,
            persisted.Id);

        Assert.True(persisted.IsActive(now));

        Assert.DoesNotContain(
            activeSessions,
            item => item.Id == expiredSession.Id);

        Assert.DoesNotContain(
            activeSessions,
            item => item.Id == revokedSession.Id);

        Assert.DoesNotContain(
            activeSessions,
            item => item.Id == unrelatedSession.Id);
    }
}
