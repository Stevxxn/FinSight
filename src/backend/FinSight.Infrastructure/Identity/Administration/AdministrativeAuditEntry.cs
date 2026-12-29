namespace FinSight.Infrastructure.Identity.Administration;

public sealed class AdministrativeAuditEntry
{
    public const int MaximumReasonLength = 500;

    public Guid Id { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public Guid TargetUserId { get; private set; }

    public AdministrativeAction Action { get; private set; }

    public AdministrativeSource Source { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    public string Reason { get; private set; } = null!;

    private AdministrativeAuditEntry()
    {
    }

    public AdministrativeAuditEntry(
        Guid? actorUserId,
        Guid targetUserId,
        AdministrativeAction action,
        AdministrativeSource source,
        DateTime occurredAtUtc,
        string reason)
    {
        if (targetUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Target user is required.",
                nameof(targetUserId));
        }

        if (!Enum.IsDefined(action))
        {
            throw new ArgumentOutOfRangeException(
                nameof(action));
        }

        if (!Enum.IsDefined(source))
        {
            throw new ArgumentOutOfRangeException(
                nameof(source));
        }

        if (actorUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Actor user identifier is invalid.",
                nameof(actorUserId));
        }

        if (source == AdministrativeSource.Api
            && actorUserId is null)
        {
            throw new ArgumentException(
                "API operations require an actor.",
                nameof(actorUserId));
        }

        if (source == AdministrativeSource.CommandLine
            && actorUserId is not null)
        {
            throw new ArgumentException(
                "CLI operations use a local operator.",
                nameof(actorUserId));
        }

        if (action == AdministrativeAction.AdministratorPromoted
            && source != AdministrativeSource.CommandLine)
        {
            throw new ArgumentException(
                "Administrator promotion requires the CLI.",
                nameof(source));
        }

        if (occurredAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "The timestamp must be UTC.",
                nameof(occurredAtUtc));
        }

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException(
                "An administrative reason is required.",
                nameof(reason));
        }

        var normalizedReason = reason.Trim();

        if (normalizedReason.Length > MaximumReasonLength
            || normalizedReason.Any(char.IsControl))
        {
            throw new ArgumentException(
                "The administrative reason is invalid.",
                nameof(reason));
        }

        Id = Guid.NewGuid();

        ActorUserId = actorUserId;

        TargetUserId = targetUserId;

        Action = action;

        Source = source;

        OccurredAtUtc = occurredAtUtc.AddTicks(
            -(occurredAtUtc.Ticks % 10));

        Reason = normalizedReason;
    }
}
