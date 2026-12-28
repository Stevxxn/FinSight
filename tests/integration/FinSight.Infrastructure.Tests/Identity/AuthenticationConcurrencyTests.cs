
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthenticationConcurrencyTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly RefreshTokenGenerator _generator = new();

    public AuthenticationConcurrencyTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    // ==================================================
    // Test data helpers
    // ==================================================

    private async Task<AuthenticationSession> CreateSessionAsync()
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

        var session = new AuthenticationSession(
            userId,
            CreatedAtUtc);

        await using var context = CreateDbContext();

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);

        await context.SaveChangesAsync();

        return session;
    }

    private async Task<RefreshToken> CreateTokenAsync(
        AuthenticationSession session)
    {
        var token = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            CreatedAtUtc);

        await using var context = CreateDbContext();

        context.RefreshTokens.Add(token);

        await context.SaveChangesAsync();

        return token;
    }

    // ==================================================
    // Session version tracking
    // ==================================================

    [Fact]
    public async Task Session_ShouldChangeVersionAfterUpdate()
    {
        var session = await CreateSessionAsync();

        await using var context = CreateDbContext();

        var tracked = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == session.Id);

        var originalVersion = context.Entry(tracked)
            .Property<uint>("Version")
            .CurrentValue;

        tracked.RegisterActivity(
            CreatedAtUtc.AddMinutes(5));

        await context.SaveChangesAsync();

        var updatedVersion = context.Entry(tracked)
            .Property<uint>("Version")
            .CurrentValue;

        Assert.NotEqual(
            originalVersion,
            updatedVersion);

        await using var verificationContext =
            CreateDbContext();

        var persisted = await verificationContext
            .AuthenticationSessions
            .SingleAsync(item => item.Id == session.Id);

        var persistedVersion = verificationContext
            .Entry(persisted)
            .Property<uint>("Version")
            .CurrentValue;

        Assert.Equal(
            updatedVersion,
            persistedVersion);
    }

    // ==================================================
    // Refresh token version tracking
    // ==================================================

    [Fact]
    public async Task Token_ShouldChangeVersionAfterUpdate()
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        await using var context = CreateDbContext();

        var tracked = await context.RefreshTokens
            .SingleAsync(item => item.Id == token.Id);

        var originalVersion = context.Entry(tracked)
            .Property<uint>("Version")
            .CurrentValue;

        tracked.Revoke(
            CreatedAtUtc.AddMinutes(5));

        await context.SaveChangesAsync();

        var updatedVersion = context.Entry(tracked)
            .Property<uint>("Version")
            .CurrentValue;

        Assert.NotEqual(
            originalVersion,
            updatedVersion);

        await using var verificationContext =
            CreateDbContext();

        var persisted = await verificationContext
            .RefreshTokens
            .SingleAsync(item => item.Id == token.Id);

        var persistedVersion = verificationContext
            .Entry(persisted)
            .Property<uint>("Version")
            .CurrentValue;

        Assert.Equal(
            updatedVersion,
            persistedVersion);
    }

    // ==================================================
    // Conflicting session updates
    // ==================================================

    [Fact]
    public async Task Session_ShouldRejectStaleActivityUpdate()
    {
        var session = await CreateSessionAsync();

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var first = await firstContext.AuthenticationSessions
            .SingleAsync(item => item.Id == session.Id);

        var second = await secondContext.AuthenticationSessions
            .SingleAsync(item => item.Id == session.Id);

        var firstActivity =
            CreatedAtUtc.AddMinutes(5);

        var secondActivity =
            CreatedAtUtc.AddMinutes(10);

        first.RegisterActivity(firstActivity);

        second.RegisterActivity(secondActivity);

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            async () =>
            {
                await secondContext.SaveChangesAsync();
            });

        await using var verificationContext =
            CreateDbContext();

        var persisted = await verificationContext
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            firstActivity,
            persisted.LastActivityAtUtc);

        Assert.NotEqual(
            secondActivity,
            persisted.LastActivityAtUtc);

        Assert.Equal(
            session.ExpiresAtUtc,
            persisted.ExpiresAtUtc);
    }

    // ==================================================
    // Session revocation versus stale activity
    // ==================================================

    [Fact]
    public async Task Session_ShouldRejectActivityAfterConcurrentRevocation()
    {
        var session = await CreateSessionAsync();

        await using var revocationContext =
            CreateDbContext();

        await using var activityContext =
            CreateDbContext();

        var revocationSession = await revocationContext
            .AuthenticationSessions
            .SingleAsync(item => item.Id == session.Id);

        var activitySession = await activityContext
            .AuthenticationSessions
            .SingleAsync(item => item.Id == session.Id);

        var revokedAt =
            CreatedAtUtc.AddMinutes(5);

        revocationSession.Revoke(
            SessionRevocationReason.UserLogout,
            revokedAt);

        activitySession.RegisterActivity(
            CreatedAtUtc.AddMinutes(10));

        await revocationContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            async () =>
            {
                await activityContext.SaveChangesAsync();
            });

        await using var verificationContext =
            CreateDbContext();

        var persisted = await verificationContext
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == session.Id);

        Assert.True(persisted.IsRevoked());

        Assert.Equal(
            revokedAt,
            persisted.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            persisted.RevocationReason);

        Assert.Equal(
            CreatedAtUtc,
            persisted.LastActivityAtUtc);

        Assert.False(
            persisted.IsActive(
                CreatedAtUtc.AddMinutes(10)));
    }

    // ==================================================
    // Conflicting refresh token updates
    // ==================================================

    [Fact]
    public async Task Token_ShouldRejectStaleRevocationUpdate()
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var first = await firstContext.RefreshTokens
            .SingleAsync(item => item.Id == token.Id);

        var second = await secondContext.RefreshTokens
            .SingleAsync(item => item.Id == token.Id);

        var firstRevocation =
            CreatedAtUtc.AddMinutes(5);

        var secondRevocation =
            CreatedAtUtc.AddMinutes(10);

        first.Revoke(firstRevocation);

        second.Revoke(secondRevocation);

        await firstContext.SaveChangesAsync();

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
            async () =>
            {
                await secondContext.SaveChangesAsync();
            });

        await using var verificationContext =
            CreateDbContext();

        var persisted = await verificationContext
            .RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == token.Id);

        Assert.True(persisted.IsRevoked());

        Assert.Equal(
            firstRevocation,
            persisted.RevokedAtUtc);

        Assert.NotEqual(
            secondRevocation,
            persisted.RevokedAtUtc);
    }

    // ==================================================
    // Independent sessions
    // ==================================================

    [Fact]
    public async Task IndependentSessions_ShouldAllowSeparateUpdates()
    {
        var firstSession = await CreateSessionAsync();

        var secondSession = new AuthenticationSession(
            firstSession.UserId,
            CreatedAtUtc);

        await using (var setupContext = CreateDbContext())
        {
            setupContext.AuthenticationSessions
                .Add(secondSession);

            await setupContext.SaveChangesAsync();
        }

        await using var firstContext = CreateDbContext();
        await using var secondContext = CreateDbContext();

        var first = await firstContext.AuthenticationSessions
            .SingleAsync(item => item.Id == firstSession.Id);

        var second = await secondContext.AuthenticationSessions
            .SingleAsync(item => item.Id == secondSession.Id);

        var firstActivity =
            CreatedAtUtc.AddMinutes(5);

        var secondActivity =
            CreatedAtUtc.AddMinutes(10);

        first.RegisterActivity(firstActivity);

        second.RegisterActivity(secondActivity);

        await firstContext.SaveChangesAsync();

        await secondContext.SaveChangesAsync();

        await using var verificationContext =
            CreateDbContext();

        var persistedFirst = await verificationContext
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == firstSession.Id);

        var persistedSecond = await verificationContext
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == secondSession.Id);

        Assert.Equal(
            firstActivity,
            persistedFirst.LastActivityAtUtc);

        Assert.Equal(
            secondActivity,
            persistedSecond.LastActivityAtUtc);

        Assert.Equal(
            persistedFirst.UserId,
            persistedSecond.UserId);

        Assert.NotEqual(
            persistedFirst.Id,
            persistedSecond.Id);
    }
}
