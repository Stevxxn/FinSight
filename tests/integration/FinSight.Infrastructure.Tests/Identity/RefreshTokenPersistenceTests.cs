
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class RefreshTokenPersistenceTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly RefreshTokenGenerator _generator = new();

    public RefreshTokenPersistenceTests(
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
        AuthenticationSession session,
        DateTime? createdAtUtc = null,
        string? tokenHash = null)
    {
        var token = new RefreshToken(
            session,
            tokenHash ?? _generator.Generate().TokenHash,
            createdAtUtc ?? CreatedAtUtc);

        await using var context = CreateDbContext();

        context.RefreshTokens.Add(token);

        await context.SaveChangesAsync();

        return token;
    }

    private async Task<RefreshToken> ReadTokenAsync(
        Guid tokenId)
    {
        await using var context = CreateDbContext();

        return await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == tokenId);
    }

    private async Task<RefreshToken> RotateTokenAsync(
        Guid tokenId,
        DateTime consumedAtUtc)
    {
        await using var context = CreateDbContext();

        var current = await context.RefreshTokens
            .SingleAsync(item => item.Id == tokenId);

        var session = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == current.SessionId);

        var replacement = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            consumedAtUtc);

        current.Consume(replacement, consumedAtUtc);

        session.RegisterActivity(consumedAtUtc);

        context.RefreshTokens.Add(replacement);

        await context.SaveChangesAsync();

        return replacement;
    }

    private async Task RevokeTokenAsync(
        Guid tokenId,
        DateTime revokedAtUtc)
    {
        await using var context = CreateDbContext();

        var token = await context.RefreshTokens
            .SingleAsync(item => item.Id == tokenId);

        token.Revoke(revokedAtUtc);

        await context.SaveChangesAsync();
    }

    // ==================================================
    // Token creation and persistence
    // ==================================================

    [Fact]
    public async Task Database_ShouldPersistRefreshToken()
    {
        var session = await CreateSessionAsync();

        var token = await CreateTokenAsync(session);

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(token.Id, persisted.Id);
        Assert.Equal(session.Id, persisted.SessionId);
        Assert.Equal(token.TokenHash, persisted.TokenHash);

        Assert.Equal(
            CreatedAtUtc,
            persisted.CreatedAtUtc);

        Assert.Equal(
            CreatedAtUtc.AddDays(7),
            persisted.ExpiresAtUtc);

        Assert.Null(persisted.ConsumedAtUtc);
        Assert.Null(persisted.RevokedAtUtc);
        Assert.Null(persisted.ReplacedByTokenId);

        Assert.True(persisted.IsActive(CreatedAtUtc));
    }

    [Fact]
    public async Task Database_ShouldPersistGeneratedTokenHash()
    {
        var session = await CreateSessionAsync();

        var material = _generator.Generate();

        var token = await CreateTokenAsync(
            session,
            tokenHash: material.TokenHash);

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(
            material.TokenHash,
            persisted.TokenHash);

        Assert.NotEqual(
            material.RawToken,
            persisted.TokenHash);

        Assert.Matches(
            @"^[0-9a-f]{64}$",
            persisted.TokenHash);

        Assert.Equal(
            _generator.Hash(material.RawToken),
            persisted.TokenHash);
    }

    [Fact]
    public async Task Database_ShouldPreserveUtcTimestamps()
    {
        var session = await CreateSessionAsync();

        var timestamp =
            CreatedAtUtc.AddTicks(1234560);

        var token = await CreateTokenAsync(
            session,
            createdAtUtc: timestamp);

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(
            timestamp,
            persisted.CreatedAtUtc);

        Assert.Equal(
            timestamp.AddDays(7),
            persisted.ExpiresAtUtc);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.CreatedAtUtc.Kind);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.ExpiresAtUtc.Kind);
    }

    [Fact]
    public async Task Database_ShouldPreserveSessionBoundedExpiration()
    {
        var session = await CreateSessionAsync();

        var tokenCreatedAt =
            CreatedAtUtc.AddDays(28);

        var token = await CreateTokenAsync(
            session,
            createdAtUtc: tokenCreatedAt);

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(
            session.ExpiresAtUtc,
            persisted.ExpiresAtUtc);

        Assert.Equal(
            TimeSpan.FromDays(2),
            persisted.ExpiresAtUtc -
            persisted.CreatedAtUtc);
    }

    [Fact]
    public async Task Database_ShouldFindTokenByHash()
    {
        var session = await CreateSessionAsync();

        var material = _generator.Generate();

        var token = await CreateTokenAsync(
            session,
            tokenHash: material.TokenHash);

        var unrelatedSession =
            await CreateSessionAsync();

        await CreateTokenAsync(unrelatedSession);

        var calculatedHash =
            _generator.Hash(material.RawToken);

        await using var context = CreateDbContext();

        var persisted = await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync(item =>
                item.TokenHash == calculatedHash);

        Assert.Equal(token.Id, persisted.Id);
        Assert.Equal(session.Id, persisted.SessionId);
    }

    // ==================================================
    // Token consumption and rotation
    // ==================================================

    [Fact]
    public async Task Database_ShouldPersistTokenConsumption()
    {
        var session = await CreateSessionAsync();

        var token = await CreateTokenAsync(session);

        var consumedAt =
            CreatedAtUtc.AddMinutes(15);

        var replacement = await RotateTokenAsync(
            token.Id,
            consumedAt);

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(
            consumedAt,
            persisted.ConsumedAtUtc);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.ConsumedAtUtc!.Value.Kind);

        Assert.Equal(
            replacement.Id,
            persisted.ReplacedByTokenId);

        Assert.True(persisted.IsConsumed());
        Assert.False(persisted.IsActive(consumedAt));
    }

    [Fact]
    public async Task Database_ShouldPersistReplacementToken()
    {
        var session = await CreateSessionAsync();

        var original = await CreateTokenAsync(session);

        var consumedAt =
            CreatedAtUtc.AddMinutes(15);

        var replacement = await RotateTokenAsync(
            original.Id,
            consumedAt);

        var persisted =
            await ReadTokenAsync(replacement.Id);

        Assert.Equal(
            session.Id,
            persisted.SessionId);

        Assert.Equal(
            replacement.TokenHash,
            persisted.TokenHash);

        Assert.NotEqual(
            original.TokenHash,
            persisted.TokenHash);

        Assert.Equal(
            consumedAt,
            persisted.CreatedAtUtc);

        Assert.Null(persisted.ConsumedAtUtc);
        Assert.Null(persisted.RevokedAtUtc);
        Assert.Null(persisted.ReplacedByTokenId);

        Assert.True(persisted.IsActive(consumedAt));

        await using var context = CreateDbContext();

        var persistedSession =
            await context.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item =>
                    item.Id == session.Id);

        Assert.Equal(
            consumedAt,
            persistedSession.LastActivityAtUtc);
    }

    [Fact]
    public async Task Database_ShouldPreserveTokenRotationChain()
    {
        var session = await CreateSessionAsync();

        var first = await CreateTokenAsync(session);

        var second = await RotateTokenAsync(
            first.Id,
            CreatedAtUtc.AddMinutes(15));

        var third = await RotateTokenAsync(
            second.Id,
            CreatedAtUtc.AddMinutes(30));

        await using var context = CreateDbContext();

        var tokens = await context.RefreshTokens
            .AsNoTracking()
            .Where(item => item.SessionId == session.Id)
            .OrderBy(item => item.CreatedAtUtc)
            .ToListAsync();

        Assert.Equal(3, tokens.Count);

        Assert.Equal(first.Id, tokens[0].Id);
        Assert.Equal(second.Id, tokens[1].Id);
        Assert.Equal(third.Id, tokens[2].Id);

        Assert.Equal(
            second.Id,
            tokens[0].ReplacedByTokenId);

        Assert.Equal(
            third.Id,
            tokens[1].ReplacedByTokenId);

        Assert.Null(tokens[2].ReplacedByTokenId);

        Assert.True(tokens[0].IsConsumed());
        Assert.True(tokens[1].IsConsumed());
        Assert.False(tokens[2].IsConsumed());

        var now = CreatedAtUtc.AddMinutes(30);

        Assert.False(tokens[0].IsActive(now));
        Assert.False(tokens[1].IsActive(now));
        Assert.True(tokens[2].IsActive(now));
    }

    // ==================================================
    // Token revocation
    // ==================================================

    [Fact]
    public async Task Database_ShouldPersistTokenRevocation()
    {
        var session = await CreateSessionAsync();

        var token = await CreateTokenAsync(session);

        var revokedAt =
            CreatedAtUtc.AddMinutes(10);

        await RevokeTokenAsync(
            token.Id,
            revokedAt);

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(
            revokedAt,
            persisted.RevokedAtUtc);

        Assert.Equal(
            DateTimeKind.Utc,
            persisted.RevokedAtUtc!.Value.Kind);

        Assert.True(persisted.IsRevoked());
        Assert.False(persisted.IsActive(revokedAt));
    }

    [Fact]
    public async Task Database_ShouldPreserveOriginalTokenRevocation()
    {
        var session = await CreateSessionAsync();

        var token = await CreateTokenAsync(session);

        var originalRevocation =
            CreatedAtUtc.AddMinutes(10);

        await RevokeTokenAsync(
            token.Id,
            originalRevocation);

        await RevokeTokenAsync(
            token.Id,
            originalRevocation.AddMinutes(5));

        var persisted = await ReadTokenAsync(token.Id);

        Assert.Equal(
            originalRevocation,
            persisted.RevokedAtUtc);
    }

    // ==================================================
    // Token availability queries
    // ==================================================

    [Fact]
    public async Task Database_ShouldQueryOnlyAvailableTokens()
    {
        var session = await CreateSessionAsync();

        var now = CreatedAtUtc.AddDays(10);

        var expired = await CreateTokenAsync(session);

        var revoked = await CreateTokenAsync(
            session,
            createdAtUtc: CreatedAtUtc.AddDays(8));

        await RevokeTokenAsync(
            revoked.Id,
            CreatedAtUtc.AddDays(9));

        var consumed = await CreateTokenAsync(
            session,
            createdAtUtc: CreatedAtUtc.AddDays(8));

        var available = await RotateTokenAsync(
            consumed.Id,
            CreatedAtUtc.AddDays(9));

        var unrelatedSession =
            await CreateSessionAsync();

        var unrelated = await CreateTokenAsync(
            unrelatedSession,
            createdAtUtc: CreatedAtUtc.AddDays(9));

        await using var context = CreateDbContext();

        var tokens = await context.RefreshTokens
            .AsNoTracking()
            .Where(item =>
                item.SessionId == session.Id &&
                item.CreatedAtUtc <= now &&
                item.ExpiresAtUtc > now &&
                item.ConsumedAtUtc == null &&
                item.RevokedAtUtc == null)
            .ToListAsync();

        var persisted = Assert.Single(tokens);

        Assert.Equal(available.Id, persisted.Id);

        Assert.True(persisted.IsActive(now));

        Assert.DoesNotContain(
            tokens,
            item => item.Id == expired.Id);

        Assert.DoesNotContain(
            tokens,
            item => item.Id == revoked.Id);

        Assert.DoesNotContain(
            tokens,
            item => item.Id == consumed.Id);

        Assert.DoesNotContain(
            tokens,
            item => item.Id == unrelated.Id);
    }

    [Fact]
    public async Task Database_ShouldExcludeTokensFromRevokedSessions()
    {
        var activeSession =
            await CreateSessionAsync();

        var revokedSession =
            await CreateSessionAsync();

        var activeToken =
            await CreateTokenAsync(activeSession);

        var revokedSessionToken =
            await CreateTokenAsync(revokedSession);

        var now = CreatedAtUtc.AddMinutes(30);

        await using (var context = CreateDbContext())
        {
            var tracked =
                await context.AuthenticationSessions
                    .SingleAsync(item =>
                        item.Id == revokedSession.Id);

            tracked.Revoke(
                SessionRevocationReason.UserLogout,
                now.AddMinutes(-1));

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var availableTokens = await (
            from token in verificationContext.RefreshTokens
                .AsNoTracking()
            join session in verificationContext.AuthenticationSessions
                .AsNoTracking()
                on token.SessionId equals session.Id
            where token.CreatedAtUtc <= now
                && token.ExpiresAtUtc > now
                && token.ConsumedAtUtc == null
                && token.RevokedAtUtc == null
                && session.CreatedAtUtc <= now
                && session.ExpiresAtUtc > now
                && session.RevokedAtUtc == null
            select token)
            .ToListAsync();

        var persisted = Assert.Single(availableTokens);

        Assert.Equal(
            activeToken.Id,
            persisted.Id);

        Assert.DoesNotContain(
            availableTokens,
            item => item.Id == revokedSessionToken.Id);

        var excludedToken =
            await ReadTokenAsync(revokedSessionToken.Id);

        // The token itself is still active, but its
        // associated session has been revoked.
        Assert.True(excludedToken.IsActive(now));
    }
}
