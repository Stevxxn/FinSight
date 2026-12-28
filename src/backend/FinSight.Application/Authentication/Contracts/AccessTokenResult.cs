namespace FinSight.Application.Authentication.Contracts;

public sealed class AccessTokenResult
{
    public AccessTokenResult(
        string accessToken,
        DateTime expiresAtUtc)
    {
        AccessToken = accessToken;
        ExpiresAtUtc = expiresAtUtc;
    }

    public string AccessToken { get; }

    public DateTime ExpiresAtUtc { get; }

    public string TokenType => "Bearer";

    public override string ToString()
    {
        return $"AccessTokenResult {{ ExpiresAtUtc = {ExpiresAtUtc:O} }}";
    }
}
