
using FinSight.Domain.Exceptions;
using FinSight.Infrastructure.Identity.Sessions;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class RefreshTokenTests
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly string TokenHash =
        new('a', 64);

    private static readonly string ReplacementHash =
        new('b', 64);

    private static AuthenticationSession CreateSession()
    {
        return new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc);
    }

    private static RefreshToken CreateToken()
    {
        return new RefreshToken(
            CreateSession(),
            TokenHash,
            CreatedAtUtc);
    }

    // ==================================================
    // Token creation and validation
    // ==================================================

    [Fact]
    public void Constructor_ShouldCreateActiveToken()
    {
        var session = CreateSession();

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        Assert.NotEqual(Guid.Empty, token.Id);
        Assert.Equal(session.Id, token.SessionId);
        Assert.Equal(TokenHash, token.TokenHash);
        Assert.Equal(CreatedAtUtc, token.CreatedAtUtc);

        Assert.Equal(
            CreatedAtUtc.AddDays(7),
            token.ExpiresAtUtc);

        Assert.Null(token.ConsumedAtUtc);
        Assert.Null(token.RevokedAtUtc);
        Assert.Null(token.ReplacedByTokenId);

        Assert.True(token.IsActive(CreatedAtUtc));
    }

    [Fact]
    public void Constructor_ShouldRejectNullSession()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new RefreshToken(
                null!,
                TokenHash,
                CreatedAtUtc));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-hash")]
    public void Constructor_ShouldRejectInvalidHash(
        string hash)
    {
        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                CreateSession(),
                hash,
                CreatedAtUtc));
    }

    [Theory]
    [InlineData(63)]
    [InlineData(65)]
    public void Constructor_ShouldRejectInvalidHashLength(
        int length)
    {
        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                CreateSession(),
                new string('a', length),
                CreatedAtUtc));
    }

    [Fact]
    public void Constructor_ShouldRejectNonHexadecimalHash()
    {
        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                CreateSession(),
                new string('z', 64),
                CreatedAtUtc));
    }

    [Fact]
    public void Constructor_ShouldNormalizeHashToLowercase()
    {
        var token = new RefreshToken(
            CreateSession(),
            new string('A', 64),
            CreatedAtUtc);

        Assert.Equal(TokenHash, token.TokenHash);
    }

    [Fact]
    public void Constructor_ShouldRejectNonUtcTimestamp()
    {
        var timestamp = DateTime.SpecifyKind(
            CreatedAtUtc,
            DateTimeKind.Local);

        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                CreateSession(),
                TokenHash,
                timestamp));
    }

    [Fact]
    public void Constructor_ShouldRejectExpiredSession()
    {
        var session = CreateSession();

        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                session,
                TokenHash,
                session.ExpiresAtUtc));
    }

    [Fact]
    public void Constructor_ShouldRejectRevokedSession()
    {
        var session = CreateSession();

        session.Revoke(
            SessionRevocationReason.UserLogout,
            CreatedAtUtc.AddMinutes(1));

        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                session,
                TokenHash,
                CreatedAtUtc.AddMinutes(2)));
    }

    [Fact]
    public void Constructor_ShouldRejectCreationBeforeLastActivity()
    {
        var session = CreateSession();

        session.RegisterActivity(
            CreatedAtUtc.AddMinutes(10));

        Assert.Throws<DomainException>(() =>
            new RefreshToken(
                session,
                TokenHash,
                CreatedAtUtc.AddMinutes(5)));
    }

    // ==================================================
    // Expiration and lifetime
    // ==================================================

    [Fact]
    public void Constructor_ShouldLimitLifetimeToSevenDays()
    {
        var token = CreateToken();

        Assert.Equal(
            TimeSpan.FromDays(7),
            token.ExpiresAtUtc - token.CreatedAtUtc);
    }

    [Fact]
    public void Constructor_ShouldNotExceedSessionExpiration()
    {
        var session = CreateSession();
        var tokenCreatedAt = CreatedAtUtc.AddDays(28);

        var token = new RefreshToken(
            session,
            TokenHash,
            tokenCreatedAt);

        Assert.Equal(
            session.ExpiresAtUtc,
            token.ExpiresAtUtc);

        Assert.Equal(
            TimeSpan.FromDays(2),
            token.ExpiresAtUtc - token.CreatedAtUtc);
    }

    [Fact]
    public void IsExpired_ShouldReturnFalseBeforeExpiration()
    {
        var token = CreateToken();

        Assert.False(
            token.IsExpired(
                token.ExpiresAtUtc.AddTicks(-1)));
    }

    [Fact]
    public void IsExpired_ShouldReturnTrueAtExpiration()
    {
        var token = CreateToken();

        Assert.True(
            token.IsExpired(token.ExpiresAtUtc));
    }

    [Fact]
    public void IsExpired_ShouldReturnTrueAfterExpiration()
    {
        var token = CreateToken();

        Assert.True(
            token.IsExpired(
                token.ExpiresAtUtc.AddSeconds(1)));
    }

    [Fact]
    public void IsActive_ShouldReturnFalseForExpiredToken()
    {
        var token = CreateToken();

        Assert.False(
            token.IsActive(token.ExpiresAtUtc));
    }

    [Fact]
    public void IsActive_ShouldRejectTimestampBeforeCreation()
    {
        var token = CreateToken();

        Assert.Throws<DomainException>(() =>
            token.IsActive(
                CreatedAtUtc.AddSeconds(-1)));
    }

    // ==================================================
    // Token consumption and replacement
    // ==================================================

    [Fact]
    public void Consume_ShouldStoreTimestampAndReplacementId()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(15);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        token.Consume(replacement, consumedAt);

        Assert.Equal(
            consumedAt,
            token.ConsumedAtUtc);

        Assert.Equal(
            replacement.Id,
            token.ReplacedByTokenId);

        Assert.True(token.IsConsumed());
        Assert.False(token.IsActive(consumedAt));
        Assert.True(replacement.IsActive(consumedAt));
    }

    [Fact]
    public void IsConsumed_ShouldReturnFalseForNewToken()
    {
        var token = CreateToken();

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectNullReplacement()
    {
        var token = CreateToken();

        Assert.Throws<ArgumentNullException>(() =>
            token.Consume(
                null!,
                CreatedAtUtc.AddMinutes(1)));
    }

    [Fact]
    public void Consume_ShouldRejectSelfReplacement()
    {
        var token = CreateToken();

        Assert.Throws<DomainException>(() =>
            token.Consume(token, CreatedAtUtc));

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectReplacementFromAnotherSession()
    {
        var token = CreateToken();
        var consumedAt = CreatedAtUtc.AddMinutes(1);

        var replacement = new RefreshToken(
            CreateSession(),
            ReplacementHash,
            consumedAt);

        Assert.Throws<DomainException>(() =>
            token.Consume(replacement, consumedAt));

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectReplacementWithSameHash()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(1);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            TokenHash,
            consumedAt);

        Assert.Throws<DomainException>(() =>
            token.Consume(replacement, consumedAt));

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectDifferentReplacementTimestamp()
    {
        var session = CreateSession();

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            CreatedAtUtc.AddMinutes(2));

        Assert.Throws<DomainException>(() =>
            token.Consume(
                replacement,
                CreatedAtUtc.AddMinutes(1)));

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectExpiredToken()
    {
        var session = CreateSession();

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            token.ExpiresAtUtc);

        Assert.Throws<DomainException>(() =>
            token.Consume(
                replacement,
                token.ExpiresAtUtc));

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectRevokedToken()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(2);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        token.Revoke(
            CreatedAtUtc.AddMinutes(1));

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        Assert.Throws<DomainException>(() =>
            token.Consume(replacement, consumedAt));
    }

    [Fact]
    public void Consume_ShouldRejectAlreadyConsumedToken()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(1);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        token.Consume(replacement, consumedAt);

        var secondReplacement = new RefreshToken(
            session,
            new string('c', 64),
            consumedAt.AddMinutes(1));

        Assert.Throws<DomainException>(() =>
            token.Consume(
                secondReplacement,
                consumedAt.AddMinutes(1)));

        Assert.Equal(
            replacement.Id,
            token.ReplacedByTokenId);

        Assert.Equal(
            consumedAt,
            token.ConsumedAtUtc);
    }

    [Fact]
    public void Consume_ShouldRejectRevokedReplacement()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(1);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        replacement.Revoke(consumedAt);

        Assert.Throws<DomainException>(() =>
            token.Consume(replacement, consumedAt));

        Assert.False(token.IsConsumed());
    }

    [Fact]
    public void Consume_ShouldRejectNonUtcTimestamp()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(1);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        var invalidTimestamp = DateTime.SpecifyKind(
            consumedAt,
            DateTimeKind.Unspecified);

        Assert.Throws<DomainException>(() =>
            token.Consume(
                replacement,
                invalidTimestamp));

        Assert.False(token.IsConsumed());
    }

    // ==================================================
    // Token revocation
    // ==================================================

    [Fact]
    public void Revoke_ShouldStoreRevocationTimestamp()
    {
        var token = CreateToken();
        var revokedAt = CreatedAtUtc.AddMinutes(10);

        token.Revoke(revokedAt);

        Assert.Equal(
            revokedAt,
            token.RevokedAtUtc);

        Assert.True(token.IsRevoked());
    }

    [Fact]
    public void IsRevoked_ShouldReturnFalseForNewToken()
    {
        var token = CreateToken();

        Assert.False(token.IsRevoked());
    }

    [Fact]
    public void IsActive_ShouldReturnFalseForRevokedToken()
    {
        var token = CreateToken();
        var revokedAt = CreatedAtUtc.AddMinutes(1);

        token.Revoke(revokedAt);

        Assert.False(token.IsActive(revokedAt));
    }

    [Fact]
    public void Revoke_ShouldPreserveOriginalTimestamp()
    {
        var token = CreateToken();
        var originalRevocation = CreatedAtUtc.AddMinutes(1);

        token.Revoke(originalRevocation);

        token.Revoke(
            originalRevocation.AddMinutes(5));

        Assert.Equal(
            originalRevocation,
            token.RevokedAtUtc);
    }

    [Fact]
    public void Revoke_ShouldRejectTimestampBeforeCreation()
    {
        var token = CreateToken();

        Assert.Throws<DomainException>(() =>
            token.Revoke(
                CreatedAtUtc.AddSeconds(-1)));

        Assert.False(token.IsRevoked());
    }

    [Fact]
    public void Revoke_ShouldRejectTimestampBeforeConsumption()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(10);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        token.Consume(replacement, consumedAt);

        Assert.Throws<DomainException>(() =>
            token.Revoke(
                consumedAt.AddMinutes(-1)));

        Assert.False(token.IsRevoked());
    }

    [Fact]
    public void Revoke_ShouldAllowConsumedTokenRevocation()
    {
        var session = CreateSession();
        var consumedAt = CreatedAtUtc.AddMinutes(1);

        var token = new RefreshToken(
            session,
            TokenHash,
            CreatedAtUtc);

        var replacement = new RefreshToken(
            session,
            ReplacementHash,
            consumedAt);

        token.Consume(replacement, consumedAt);

        token.Revoke(
            consumedAt.AddMinutes(1));

        Assert.True(token.IsConsumed());
        Assert.True(token.IsRevoked());

        Assert.Equal(
            replacement.Id,
            token.ReplacedByTokenId);
    }

    [Fact]
    public void Revoke_ShouldAllowExpiredTokenRevocation()
    {
        var token = CreateToken();
        var revokedAt = token.ExpiresAtUtc.AddDays(1);

        token.Revoke(revokedAt);

        Assert.True(token.IsExpired(revokedAt));
        Assert.True(token.IsRevoked());
        Assert.False(token.IsActive(revokedAt));
    }
}
