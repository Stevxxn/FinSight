namespace FinSight.Infrastructure.Identity.Configuration;

public sealed class GoogleSettings
{
    public string ClientId { get; }

    public GoogleSettings(string clientId)
    {
        if (string.IsNullOrWhiteSpace(clientId)
            || !clientId.EndsWith(
                ".apps.googleusercontent.com",
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "A valid Google Client ID is required.");
        }

        ClientId = clientId;
    }
}
