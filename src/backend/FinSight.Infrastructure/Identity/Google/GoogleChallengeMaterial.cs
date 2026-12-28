namespace FinSight.Infrastructure.Identity.Google;

public sealed class GoogleChallengeMaterial
{
    public string Nonce { get; }

    public string BrowserBinding { get; }

    public DateTime ExpiresAtUtc { get; }

    internal GoogleChallengeMaterial(
        string nonce,
        string browserBinding,
        DateTime expiresAtUtc)
    {
        Nonce = nonce;

        BrowserBinding = browserBinding;

        ExpiresAtUtc = expiresAtUtc;
    }

    public override string ToString()
    {
        return "[REDACTED GOOGLE CHALLENGE MATERIAL]";
    }
}
