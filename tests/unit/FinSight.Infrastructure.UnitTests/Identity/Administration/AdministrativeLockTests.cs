using FinSight.Infrastructure.Identity.Administration;
using Xunit;

namespace FinSight.Infrastructure.UnitTests.Identity.Administration;

public sealed class AdministrativeLockTests
{
    private static readonly Guid UserId = Guid.NewGuid();

    private static readonly Guid AdministratorId = Guid.NewGuid();

    private static readonly DateTime Now =
        new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

    private const string Reason = "Security incident investigation";

    [Fact]
    public void Constructor_ShouldCreateIndefiniteLock()
    {
        var accountLock = new AdministrativeLock(
            UserId,
            AdministratorId,
            Now,
            null,
            Reason);

        Assert.Equal(UserId, accountLock.UserId);
        Assert.Equal(AdministratorId, accountLock.LockedByUserId);
        Assert.Equal(Now, accountLock.LockedAtUtc);
        Assert.Null(accountLock.LockedUntilUtc);
        Assert.True(accountLock.IsIndefinite);
        Assert.Equal(Reason, accountLock.Reason);
    }

    [Fact]
    public void Constructor_ShouldCreateTemporaryLock()
    {
        var expiration = Now.AddHours(24);

        var accountLock = new AdministrativeLock(
            UserId,
            AdministratorId,
            Now,
            expiration,
            Reason);

        Assert.False(accountLock.IsIndefinite);
        Assert.Equal(expiration, accountLock.LockedUntilUtc);
    }

    [Fact]
    public void IsActive_ShouldReturnTrueForIndefiniteLock()
    {
        var accountLock = CreateIndefiniteLock();

        Assert.True(accountLock.IsActive(Now));
        Assert.True(accountLock.IsActive(Now.AddYears(10)));
    }

    [Fact]
    public void IsActive_ShouldReturnFalseBeforeCreation()
    {
        var accountLock = CreateIndefiniteLock();

        Assert.False(accountLock.IsActive(Now.AddSeconds(-1)));
    }

    [Fact]
    public void IsActive_ShouldReturnTrueBeforeExpiration()
    {
        var accountLock = CreateTemporaryLock();

        Assert.True(accountLock.IsActive(Now));
        Assert.True(accountLock.IsActive(Now.AddMinutes(59)));
    }

    [Fact]
    public void IsActive_ShouldReturnFalseAtExpiration()
    {
        var accountLock = CreateTemporaryLock();

        Assert.False(accountLock.IsActive(Now.AddHours(1)));
    }

    [Fact]
    public void IsActive_ShouldReturnFalseAfterExpiration()
    {
        var accountLock = CreateTemporaryLock();

        Assert.False(accountLock.IsActive(Now.AddHours(2)));
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyUserId()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                Guid.Empty,
                AdministratorId,
                Now,
                null,
                Reason));
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyAdministratorId()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                Guid.Empty,
                Now,
                null,
                Reason));
    }

    [Fact]
    public void Constructor_ShouldRejectSelfLock()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                UserId,
                Now,
                null,
                Reason));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-60)]
    public void Constructor_ShouldRejectInvalidExpiration(
        int minutes)
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                AdministratorId,
                Now,
                Now.AddMinutes(minutes),
                Reason));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Constructor_ShouldRejectNonUtcCreation(
        DateTimeKind kind)
    {
        var timestamp = DateTime.SpecifyKind(Now, kind);

        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                AdministratorId,
                timestamp,
                null,
                Reason));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Constructor_ShouldRejectNonUtcExpiration(
        DateTimeKind kind)
    {
        var expiration = DateTime.SpecifyKind(
            Now.AddHours(1),
            kind);

        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                AdministratorId,
                Now,
                expiration,
                Reason));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid\nreason")]
    [InlineData("Invalid\treason")]
    public void Constructor_ShouldRejectInvalidReason(
        string? reason)
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                AdministratorId,
                Now,
                null,
                reason!));
    }

    [Fact]
    public void Constructor_ShouldRejectReasonExceedingMaximum()
    {
        var reason = new string('a', 501);

        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                AdministratorId,
                Now,
                null,
                reason));
    }

    [Fact]
    public void Constructor_ShouldAcceptMaximumReasonLength()
    {
        var reason = new string('a', 500);

        var accountLock = new AdministrativeLock(
            UserId,
            AdministratorId,
            Now,
            null,
            reason);

        Assert.Equal(500, accountLock.Reason.Length);
    }

    [Fact]
    public void Constructor_ShouldTrimReason()
    {
        var accountLock = new AdministrativeLock(
            UserId,
            AdministratorId,
            Now,
            null,
            "  Security investigation  ");

        Assert.Equal(
            "Security investigation",
            accountLock.Reason);
    }

    [Fact]
    public void Constructor_ShouldNormalizeTimestampPrecision()
    {
        var accountLock = new AdministrativeLock(
            UserId,
            AdministratorId,
            Now.AddTicks(7),
            Now.AddHours(1).AddTicks(9),
            Reason);

        Assert.Equal(Now, accountLock.LockedAtUtc);

        Assert.Equal(
            Now.AddHours(1),
            accountLock.LockedUntilUtc);
    }

    [Fact]
    public void Constructor_ShouldRejectExpirationWithinSameMicrosecond()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeLock(
                UserId,
                AdministratorId,
                Now,
                Now.AddTicks(1),
                Reason));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void IsActive_ShouldRejectNonUtcTimestamp(
        DateTimeKind kind)
    {
        var accountLock = CreateIndefiniteLock();

        Assert.Throws<ArgumentException>(() =>
            accountLock.IsActive(
                DateTime.SpecifyKind(Now, kind)));
    }

    private static AdministrativeLock CreateIndefiniteLock()
    {
        return new AdministrativeLock(
            UserId,
            AdministratorId,
            Now,
            null,
            Reason);
    }

    private static AdministrativeLock CreateTemporaryLock()
    {
        return new AdministrativeLock(
            UserId,
            AdministratorId,
            Now,
            Now.AddHours(1),
            Reason);
    }
}
