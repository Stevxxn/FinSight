namespace FinSight.Application.Authentication.Contracts;

public sealed record AuthenticatedUser(
    Guid Id,
    string Email,
    bool EmailConfirmed,
    DateTime CreatedAtUtc,
    IReadOnlyCollection<string> Roles);
