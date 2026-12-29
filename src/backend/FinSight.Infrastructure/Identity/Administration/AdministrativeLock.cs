namespace FinSight.Infrastructure.Identity.Administration;

public sealed class AdministrativeLock
{
    public Guid UserId { get; private set; }

    public Guid LockedByUserId { get; private set; }

    public DateTime LockedAtUtc { get; private set; }

    public DateTime? LockedUntilUtc { get; private set; }

    public bool IsIndefinite { get; private set; }

    public string Reason { get; private set; } = null!;

    private AdministrativeLock()
    {
    }

    public AdministrativeLock(
        Guid userId,
        Guid lockedByUserId,
        DateTime lockedAtUtc,
        DateTime? lockedUntilUtc,
        string reason)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "Target user is required.",
                nameof(userId));
        }

        if (lockedByUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Administrator is required.",
                nameof(lockedByUserId));
        }

        if (userId == lockedByUserId)
        {
            throw new ArgumentException(
                "Administrators cannot lock themselves.");
        }

        if (lockedAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "The lock timestamp must be UTC.",
                nameof(lockedAtUtc));
        }

        lockedAtUtc = lockedAtUtc.AddTicks(
            -(lockedAtUtc.Ticks % 10));

        if (lockedUntilUtc.HasValue)
        {
            if (lockedUntilUtc.Value.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException(
                    "The expiration timestamp must be UTC.",
                    nameof(lockedUntilUtc));
            }

            lockedUntilUtc = lockedUntilUtc.Value.AddTicks(
                -(lockedUntilUtc.Value.Ticks % 10));

            if (lockedUntilUtc.Value <= lockedAtUtc)
            {
                throw new ArgumentException(
                    "Lock expiration must be after creation.",
                    nameof(lockedUntilUtc));
            }
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException(
                "A lock reason is required.",
                nameof(reason));
        }

        var normalizedReason = reason.Trim();

        if (normalizedReason.Length >
                AdministrativeAuditEntry.MaximumReasonLength
            || normalizedReason.Any(char.IsControl))
        {
            throw new ArgumentException(
                "The lock reason is invalid.",
                nameof(reason));
        }

        UserId = userId;

        LockedByUserId = lockedByUserId;

        LockedAtUtc = lockedAtUtc;

        LockedUntilUtc = lockedUntilUtc;

        IsIndefinite = lockedUntilUtc is null;

        Reason = normalizedReason;
    }

    public bool IsActive(DateTime utcNow)
    {
        if (utcNow.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "The timestamp must be UTC.",
                nameof(utcNow));
        }

        return utcNow >= LockedAtUtc
            && (IsIndefinite || LockedUntilUtc > utcNow);
    }
}
