namespace FinSight.Infrastructure.Identity.Administration;

public sealed class AdministrativeSecurityEvent
{
    public Guid Id { get; private set; }

    public Guid? ActorUserId { get; private set; }

    public Guid? RequestedTargetUserId { get; private set; }

    public string Operation { get; private set; } = null!;

    public int StatusCode { get; private set; }

    public DateTime OccurredAtUtc { get; private set; }

    private AdministrativeSecurityEvent()
    {
    }

    public AdministrativeSecurityEvent(
        Guid? actorUserId,
        Guid? requestedTargetUserId,
        string operation,
        int statusCode,
        DateTime occurredAtUtc)
    {
        if (actorUserId == Guid.Empty
            || requestedTargetUserId == Guid.Empty)
        {
            throw new ArgumentException(
                "Invalid user identifier.");
        }

        if (operation is not (
            "ListUsers"
            or "GetUser"
            or "LockUser"
            or "UnlockUser"
            or "RevokeSessions"))
        {
            throw new ArgumentException(
                "Unsupported administrative operation.",
                nameof(operation));
        }

        if (statusCode is not (400 or 401 or 403 or 404 or 409))
        {
            throw new ArgumentOutOfRangeException(
                nameof(statusCode));
        }

        if (occurredAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "The timestamp must be UTC.",
                nameof(occurredAtUtc));
        }

        Id = Guid.NewGuid();

        ActorUserId = actorUserId;

        RequestedTargetUserId = requestedTargetUserId;

        Operation = operation;

        StatusCode = statusCode;

        OccurredAtUtc = occurredAtUtc.AddTicks(
            -(occurredAtUtc.Ticks % 10));
    }
}
