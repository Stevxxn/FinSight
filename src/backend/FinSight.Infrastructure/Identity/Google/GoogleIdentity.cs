namespace FinSight.Infrastructure.Identity.Google;

public sealed record GoogleIdentity(
    string Subject,
    string Email,
    bool EmailVerified,
    string? Nonce);
