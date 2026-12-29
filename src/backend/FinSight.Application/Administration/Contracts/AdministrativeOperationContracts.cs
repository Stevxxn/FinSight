namespace FinSight.Application.Administration.Contracts;

public sealed record LockUserRequest
{
    public string? Reason { get; init; }

    public bool IsIndefinite { get; init; }

    public DateTimeOffset? LockedUntilUtc { get; init; }
}

public sealed record AdministrativeReasonRequest
{
    public string? Reason { get; init; }
}

public enum AdministrativeOperationStatus
{
    Succeeded = 1,
    InvalidRequest = 2,
    InvalidActorSession = 3,
    Forbidden = 4,
    UserNotFound = 5,
    ProtectedAccount = 6,
    AlreadyLocked = 7,
    NotLocked = 8
}

public sealed record AdministrativeOperationResult(
    AdministrativeOperationStatus Status,
    int RevokedSessions = 0);
