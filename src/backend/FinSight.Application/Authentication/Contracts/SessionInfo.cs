
namespace FinSight.Application.Authentication.Contracts;

public sealed record SessionInfo(
    Guid Id,
    DateTime CreatedAtUtc,
    DateTime ExpiresAtUtc,
    DateTime LastActivityAtUtc,
    string? IpAddress,
    string? UserAgent,
    bool IsCurrent);
