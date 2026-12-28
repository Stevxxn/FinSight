
namespace FinSight.Infrastructure.Identity.Tokens;

public sealed class RefreshTokenMaterial
{
    public string RawToken { get; }

    public string TokenHash { get; }

    internal RefreshTokenMaterial(
        string rawToken,
        string tokenHash)
    {
        RawToken = rawToken;

        TokenHash = tokenHash;
    }

    public override string ToString()
    {
        return "[REDACTED REFRESH TOKEN MATERIAL]";
    }
}
