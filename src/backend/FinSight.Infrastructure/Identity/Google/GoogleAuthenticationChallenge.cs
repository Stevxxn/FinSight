namespace FinSight.Infrastructure.Identity.Google;

public sealed class GoogleAuthenticationChallenge
{
    public Guid Id { get; private set; }

    public string NonceHash { get; private set; } = null!;

    public string BrowserBindingHash { get; private set; } = null!;

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    private GoogleAuthenticationChallenge()
    {
    }

    internal GoogleAuthenticationChallenge(
        string nonceHash,
        string browserBindingHash,
        DateTime createdAtUtc)
    {
        Id = Guid.NewGuid();

        NonceHash = nonceHash;

        BrowserBindingHash = browserBindingHash;

        CreatedAtUtc = createdAtUtc;

        ExpiresAtUtc = createdAtUtc.AddMinutes(5);
    }
}
