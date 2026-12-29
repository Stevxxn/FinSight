using FinSight.Infrastructure.Identity.Administration;
using Xunit;

namespace FinSight.Infrastructure.UnitTests.Identity.Administration;

public sealed class AdministrativeAuditEntryTests
{
    private static readonly Guid AdministratorId = Guid.NewGuid();

    private static readonly Guid TargetUserId = Guid.NewGuid();

    private static readonly DateTime Now =
        new(2026, 12, 29, 12, 0, 0, DateTimeKind.Utc);

    private const string Reason = "Administrative security operation";

    [Fact]
    public void Constructor_ShouldCreateCliPromotionEntry()
    {
        var entry = new AdministrativeAuditEntry(
            null,
            TargetUserId,
            AdministrativeAction.AdministratorPromoted,
            AdministrativeSource.CommandLine,
            Now,
            Reason);

        Assert.NotEqual(Guid.Empty, entry.Id);
        Assert.Null(entry.ActorUserId);
        Assert.Equal(TargetUserId, entry.TargetUserId);

        Assert.Equal(
            AdministrativeAction.AdministratorPromoted,
            entry.Action);

        Assert.Equal(
            AdministrativeSource.CommandLine,
            entry.Source);

        Assert.Equal(Now, entry.OccurredAtUtc);
        Assert.Equal(Reason, entry.Reason);
    }

    [Theory]
    [InlineData(AdministrativeAction.AccountTemporarilyLocked)]
    [InlineData(AdministrativeAction.AccountIndefinitelyLocked)]
    [InlineData(AdministrativeAction.AccountUnlocked)]
    [InlineData(AdministrativeAction.SessionsRevoked)]
    public void Constructor_ShouldCreateApiAuditEntry(
        AdministrativeAction action)
    {
        var entry = new AdministrativeAuditEntry(
            AdministratorId,
            TargetUserId,
            action,
            AdministrativeSource.Api,
            Now,
            Reason);

        Assert.Equal(AdministratorId, entry.ActorUserId);
        Assert.Equal(TargetUserId, entry.TargetUserId);
        Assert.Equal(action, entry.Action);
        Assert.Equal(AdministrativeSource.Api, entry.Source);
    }

    [Fact]
    public void Constructor_ShouldGenerateUniqueIdentifiers()
    {
        var first = CreateEntry();
        var second = CreateEntry();

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyTarget()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeAuditEntry(
                AdministratorId,
                Guid.Empty,
                AdministrativeAction.SessionsRevoked,
                AdministrativeSource.Api,
                Now,
                Reason));
    }

    [Fact]
    public void Constructor_ShouldRejectEmptyActor()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeAuditEntry(
                Guid.Empty,
                TargetUserId,
                AdministrativeAction.SessionsRevoked,
                AdministrativeSource.Api,
                Now,
                Reason));
    }

    [Fact]
    public void Constructor_ShouldRejectApiWithoutActor()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeAuditEntry(
                null,
                TargetUserId,
                AdministrativeAction.SessionsRevoked,
                AdministrativeSource.Api,
                Now,
                Reason));
    }

    [Fact]
    public void Constructor_ShouldRejectCliWithActor()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeAuditEntry(
                AdministratorId,
                TargetUserId,
                AdministrativeAction.AdministratorPromoted,
                AdministrativeSource.CommandLine,
                Now,
                Reason));
    }

    [Fact]
    public void Constructor_ShouldRejectApiPromotion()
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeAuditEntry(
                AdministratorId,
                TargetUserId,
                AdministrativeAction.AdministratorPromoted,
                AdministrativeSource.Api,
                Now,
                Reason));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public void Constructor_ShouldRejectUnknownAction(int action)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AdministrativeAuditEntry(
                AdministratorId,
                TargetUserId,
                (AdministrativeAction)action,
                AdministrativeSource.Api,
                Now,
                Reason));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public void Constructor_ShouldRejectUnknownSource(int source)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AdministrativeAuditEntry(
                AdministratorId,
                TargetUserId,
                AdministrativeAction.SessionsRevoked,
                (AdministrativeSource)source,
                Now,
                Reason));
    }

    [Theory]
    [InlineData(DateTimeKind.Local)]
    [InlineData(DateTimeKind.Unspecified)]
    public void Constructor_ShouldRejectNonUtcTimestamp(
        DateTimeKind kind)
    {
        Assert.Throws<ArgumentException>(() =>
            new AdministrativeAuditEntry(
                AdministratorId,
                TargetUserId,
                AdministrativeAction.SessionsRevoked,
                AdministrativeSource.Api,
                DateTime.SpecifyKind(Now, kind),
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
            CreateEntry(reason!));
    }

    [Fact]
    public void Constructor_ShouldRejectReasonExceedingMaximum()
    {
        Assert.Throws<ArgumentException>(() =>
            CreateEntry(new string('a', 501)));
    }

    [Fact]
    public void Constructor_ShouldAcceptMaximumReasonLength()
    {
        var entry = CreateEntry(new string('a', 500));

        Assert.Equal(500, entry.Reason.Length);
    }

    [Fact]
    public void Constructor_ShouldTrimReason()
    {
        var entry = CreateEntry("  Security investigation  ");

        Assert.Equal("Security investigation", entry.Reason);
    }

    [Fact]
    public void Constructor_ShouldNormalizeTimestampPrecision()
    {
        var entry = new AdministrativeAuditEntry(
            AdministratorId,
            TargetUserId,
            AdministrativeAction.SessionsRevoked,
            AdministrativeSource.Api,
            Now.AddTicks(7),
            Reason);

        Assert.Equal(Now, entry.OccurredAtUtc);
    }

    private static AdministrativeAuditEntry CreateEntry(
        string reason = Reason)
    {
        return new AdministrativeAuditEntry(
            AdministratorId,
            TargetUserId,
            AdministrativeAction.SessionsRevoked,
            AdministrativeSource.Api,
            Now,
            reason);
    }
}
