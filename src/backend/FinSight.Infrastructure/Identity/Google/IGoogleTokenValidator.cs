namespace FinSight.Infrastructure.Identity.Google;

public interface IGoogleTokenValidator
{
    Task<GoogleIdentity?> ValidateAsync(
        string idToken,
        CancellationToken cancellationToken = default);
}
