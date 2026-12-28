
using FinSight.Domain.Exceptions;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class AuthenticationSessionTests
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static AuthenticationSession CreateSession()
    {
        return new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc);
    }

    // ==================================================
    // Session creation
    // ==================================================

    [Fact]
    public void Constructor_ShouldCreateActiveSession()
    {
        var userId = Guid.NewGuid();

        var session = new AuthenticationSession(
            userId,
            CreatedAtUtc);

        Assert.NotEqual(Guid.Empty, session.Id);
        Assert.Equal(userId, session.UserId);
        Assert.Equal(CreatedAtUtc, session.CreatedAtUtc);
        Assert.Equal(CreatedAtUtc, session.LastActivityAtUtc);

        Assert.Equal(
            CreatedAtUtc.AddDays(30),
            session.ExpiresAtUtc);

        Assert.Null(session.RevokedAtUtc);
        Assert.Null(session.RevocationReason);
        Assert.Null(session.IpAddress);
        Assert.Null(session.UserAgent);

        Assert.True(session.IsActive(CreatedAtUtc));
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyUserId()
    {
        Assert.Throws<DomainException>(() =>
            new AuthenticationSession(
                Guid.Empty,
                CreatedAtUtc));
    }

    [Fact]
    public void Constructor_ShouldRejectDefaultTimestamp()
    {
        Assert.Throws<DomainException>(() =>
            new AuthenticationSession(
                Guid.NewGuid(),
                default));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Constructor_ShouldRejectNonUtcTimestamp(
        DateTimeKind kind)
    {
        var timestamp = DateTime.SpecifyKind(
            CreatedAtUtc,
            kind);

        Assert.Throws<DomainException>(() =>
            new AuthenticationSession(
                Guid.NewGuid(),
                timestamp));
    }

    // ==================================================
    // IP address validation
    // ==================================================

    [Theory]
    [InlineData("192.168.1.10", "192.168.1.10")]
    [InlineData("2001:0db8:0:0:0:0:0:1", "2001:db8::1")]
    [InlineData(" 127.0.0.1 ", "127.0.0.1")]
    public void Constructor_ShouldNormalizeValidIpAddress(
        string input,
        string expected)
    {
        var session = new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc,
            ipAddress: input);

        Assert.Equal(expected, session.IpAddress);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_ShouldTreatBlankIpAddressAsNull(
        string input)
    {
        var session = new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc,
            ipAddress: input);

        Assert.Null(session.IpAddress);
    }

    [Theory]
    [InlineData("not-an-ip-address")]
    [InlineData("fe80::1%3")]
    public void Constructor_ShouldRejectInvalidIpAddress(
        string input)
    {
        Assert.Throws<DomainException>(() =>
            new AuthenticationSession(
                Guid.NewGuid(),
                CreatedAtUtc,
                ipAddress: input));
    }

    // ==================================================
    // User Agent validation
    // ==================================================

    [Fact]
    public void Constructor_ShouldNormalizeUserAgent()
    {
        var session = new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc,
            userAgent: "  FinSight Browser  ");

        Assert.Equal(
            "FinSight Browser",
            session.UserAgent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Constructor_ShouldTreatBlankUserAgentAsNull(
        string input)
    {
        var session = new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc,
            userAgent: input);

        Assert.Null(session.UserAgent);
    }

    [Fact]
    public void Constructor_ShouldAcceptMaximumUserAgentLength()
    {
        var userAgent = new string(
            'a',
            AuthenticationDefaults.MaximumUserAgentLength);

        var session = new AuthenticationSession(
            Guid.NewGuid(),
            CreatedAtUtc,
            userAgent: userAgent);

        Assert.Equal(userAgent, session.UserAgent);
    }

    [Fact]
    public void Constructor_ShouldRejectOversizedUserAgent()
    {
        var userAgent = new string(
            'a',
            AuthenticationDefaults.MaximumUserAgentLength + 1);

        Assert.Throws<DomainException>(() =>
            new AuthenticationSession(
                Guid.NewGuid(),
                CreatedAtUtc,
                userAgent: userAgent));
    }

    [Fact]
    public void Constructor_ShouldRejectControlCharacters()
    {
        Assert.Throws<DomainException>(() =>
            new AuthenticationSession(
                Guid.NewGuid(),
                CreatedAtUtc,
                userAgent: "Browser\r\nInjectedHeader"));
    }

    // ==================================================
    // Expiration and session state
    // ==================================================

    [Fact]
    public void IsExpired_ShouldReturnFalseBeforeExpiration()
    {
        var session = CreateSession();

        Assert.False(
            session.IsExpired(
                session.ExpiresAtUtc.AddTicks(-1)));
    }

    [Fact]
    public void IsExpired_ShouldReturnTrueAtExpiration()
    {
        var session = CreateSession();

        Assert.True(
            session.IsExpired(session.ExpiresAtUtc));
    }

    [Fact]
    public void IsExpired_ShouldReturnTrueAfterExpiration()
    {
        var session = CreateSession();

        Assert.True(
            session.IsExpired(
                session.ExpiresAtUtc.AddSeconds(1)));
    }

    [Fact]
    public void IsActive_ShouldReturnFalseForExpiredSession()
    {
        var session = CreateSession();

        Assert.False(
            session.IsActive(session.ExpiresAtUtc));
    }

    [Fact]
    public void IsActive_ShouldRejectTimestampBeforeCreation()
    {
        var session = CreateSession();

        Assert.Throws<DomainException>(() =>
            session.IsActive(
                CreatedAtUtc.AddSeconds(-1)));
    }

    [Fact]
    public void IsExpired_ShouldRejectNonUtcTimestamp()
    {
        var session = CreateSession();

        var timestamp = DateTime.SpecifyKind(
            CreatedAtUtc,
            DateTimeKind.Unspecified);

        Assert.Throws<DomainException>(() =>
            session.IsExpired(timestamp));
    }

    // ==================================================
    // Session activity
    // ==================================================

    [Fact]
    public void RegisterActivity_ShouldUpdateLastActivity()
    {
        var session = CreateSession();
        var activityAt = CreatedAtUtc.AddMinutes(10);

        session.RegisterActivity(activityAt);

        Assert.Equal(
            activityAt,
            session.LastActivityAtUtc);
    }

    [Fact]
    public void RegisterActivity_ShouldNotExtendExpiration()
    {
        var session = CreateSession();
        var originalExpiration = session.ExpiresAtUtc;

        session.RegisterActivity(
            CreatedAtUtc.AddDays(20));

        Assert.Equal(
            originalExpiration,
            session.ExpiresAtUtc);
    }

    [Fact]
    public void RegisterActivity_ShouldAcceptSameTimestamp()
    {
        var session = CreateSession();

        session.RegisterActivity(CreatedAtUtc);

        Assert.Equal(
            CreatedAtUtc,
            session.LastActivityAtUtc);
    }

    [Fact]
    public void RegisterActivity_ShouldRejectExpiredSession()
    {
        var session = CreateSession();

        Assert.Throws<DomainException>(() =>
            session.RegisterActivity(
                session.ExpiresAtUtc));
    }

    [Fact]
    public void RegisterActivity_ShouldRejectRevokedSession()
    {
        var session = CreateSession();

        session.Revoke(
            SessionRevocationReason.UserLogout,
            CreatedAtUtc.AddMinutes(5));

        Assert.Throws<DomainException>(() =>
            session.RegisterActivity(
                CreatedAtUtc.AddMinutes(10)));
    }

    [Fact]
    public void RegisterActivity_ShouldRejectBackwardActivity()
    {
        var session = CreateSession();

        session.RegisterActivity(
            CreatedAtUtc.AddMinutes(10));

        Assert.Throws<DomainException>(() =>
            session.RegisterActivity(
                CreatedAtUtc.AddMinutes(5)));

        Assert.Equal(
            CreatedAtUtc.AddMinutes(10),
            session.LastActivityAtUtc);
    }

    [Fact]
    public void RegisterActivity_ShouldRejectNonUtcTimestamp()
    {
        var session = CreateSession();

        var timestamp = DateTime.SpecifyKind(
            CreatedAtUtc.AddMinutes(5),
            DateTimeKind.Local);

        Assert.Throws<DomainException>(() =>
            session.RegisterActivity(timestamp));
    }

    // ==================================================
    // Session revocation
    // ==================================================

    [Fact]
    public void Revoke_ShouldStoreTimestampAndReason()
    {
        var session = CreateSession();
        var revokedAt = CreatedAtUtc.AddMinutes(15);

        session.Revoke(
            SessionRevocationReason.UserLogout,
            revokedAt);

        Assert.Equal(
            revokedAt,
            session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            session.RevocationReason);
    }

    [Fact]
    public void IsRevoked_ShouldReturnFalseForNewSession()
    {
        var session = CreateSession();

        Assert.False(session.IsRevoked());
    }

    [Fact]
    public void IsRevoked_ShouldReturnTrueAfterRevocation()
    {
        var session = CreateSession();

        session.Revoke(
            SessionRevocationReason.UserLogout,
            CreatedAtUtc.AddMinutes(1));

        Assert.True(session.IsRevoked());
    }

    [Fact]
    public void IsActive_ShouldReturnFalseAfterRevocation()
    {
        var session = CreateSession();
        var revokedAt = CreatedAtUtc.AddMinutes(5);

        session.Revoke(
            SessionRevocationReason.UserLogout,
            revokedAt);

        Assert.False(session.IsActive(revokedAt));
    }

    [Fact]
    public void Revoke_ShouldPreserveOriginalRevocation()
    {
        var session = CreateSession();
        var originalRevocation = CreatedAtUtc.AddMinutes(5);

        session.Revoke(
            SessionRevocationReason.UserLogout,
            originalRevocation);

        session.Revoke(
            SessionRevocationReason.AdministratorRevocation,
            CreatedAtUtc.AddMinutes(10));

        Assert.Equal(
            originalRevocation,
            session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            session.RevocationReason);
    }

    [Fact]
    public void Revoke_ShouldRejectInvalidReason()
    {
        var session = CreateSession();

        Assert.Throws<DomainException>(() =>
            session.Revoke(
                (SessionRevocationReason)999,
                CreatedAtUtc.AddMinutes(5)));

        Assert.False(session.IsRevoked());
    }

    [Fact]
    public void Revoke_ShouldRejectTimestampBeforeLastActivity()
    {
        var session = CreateSession();

        session.RegisterActivity(
            CreatedAtUtc.AddMinutes(10));

        Assert.Throws<DomainException>(() =>
            session.Revoke(
                SessionRevocationReason.UserLogout,
                CreatedAtUtc.AddMinutes(5)));

        Assert.False(session.IsRevoked());
    }

    [Fact]
    public void Revoke_ShouldAllowExpiredSessionRevocation()
    {
        var session = CreateSession();
        var revokedAt = session.ExpiresAtUtc.AddDays(1);

        session.Revoke(
            SessionRevocationReason.SecurityIncident,
            revokedAt);

        Assert.True(session.IsExpired(revokedAt));
        Assert.True(session.IsRevoked());
        Assert.False(session.IsActive(revokedAt));
    }

    [Fact]
    public void Revoke_ShouldRejectNonUtcTimestamp()
    {
        var session = CreateSession();

        var timestamp = DateTime.SpecifyKind(
            CreatedAtUtc.AddMinutes(5),
            DateTimeKind.Unspecified);

        Assert.Throws<DomainException>(() =>
            session.Revoke(
                SessionRevocationReason.UserLogout,
                timestamp));

        Assert.False(session.IsRevoked());
    }
}
