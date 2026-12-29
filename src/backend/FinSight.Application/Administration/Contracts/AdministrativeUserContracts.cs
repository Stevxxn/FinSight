namespace FinSight.Application.Administration.Contracts;

public sealed record AdministrativeUserInfo(
    Guid Id,
    string? Email,
    bool EmailConfirmed,
    DateTime CreatedAtUtc,
    IReadOnlyList<string> Roles,
    bool IsAutomaticallyLocked,
    DateTimeOffset? AutomaticLockoutEnd,
    bool IsAdministrativelyLocked,
    bool IsIndefinitelyLocked,
    DateTime? AdministrativeLockUntilUtc);

public sealed record AdministrativeUserPage(
    int Page,
    int PageSize,
    int TotalCount,
    IReadOnlyList<AdministrativeUserInfo> Items);
