namespace FinSight.Infrastructure.Identity.Maintenance;

public sealed record SecurityMaintenanceResult(
    long DeletedGoogleChallenges,
    long DeletedSessions,
    long DeletedRefreshTokens,
    long DeletedSecurityEvents)
{
    public long TotalDeleted =>
        DeletedGoogleChallenges
        + DeletedSessions
        + DeletedRefreshTokens
        + DeletedSecurityEvents;
}
