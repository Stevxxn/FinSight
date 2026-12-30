namespace FinSight.Infrastructure.Identity.Maintenance;

public sealed class SecurityMaintenanceSettings
{
    public const string SectionName = "SecurityMaintenance";

    public bool Enabled { get; init; } = false;

    public int IntervalMinutes { get; init; } = 60;

    public int SessionRetentionDays { get; init; } = 30;

    public int SecurityEventRetentionDays { get; init; } = 90;

    public int BatchSize { get; init; } = 100;

    public void Validate()
    {
        if (IntervalMinutes is < 1 or > 1440)
        {
            throw new InvalidOperationException(
                "Maintenance interval must be between 1 and 1440 minutes.");
        }

        if (SessionRetentionDays is < 1 or > 3650)
        {
            throw new InvalidOperationException(
                "Session retention must be between 1 and 3650 days.");
        }

        if (SecurityEventRetentionDays is < 1 or > 3650)
        {
            throw new InvalidOperationException(
                "Security event retention must be between 1 and 3650 days.");
        }

        if (BatchSize is < 1 or > 1000)
        {
            throw new InvalidOperationException(
                "Maintenance batch size must be between 1 and 1000.");
        }
    }
}
