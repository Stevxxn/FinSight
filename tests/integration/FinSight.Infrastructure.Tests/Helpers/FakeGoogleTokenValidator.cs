
using System.Collections.Concurrent;
using FinSight.Infrastructure.Identity.Google;

namespace FinSight.Infrastructure.Tests.Helpers;

internal sealed class FakeGoogleTokenValidator
    : IGoogleTokenValidator
{
    private readonly ConcurrentDictionary<string, GoogleIdentity>
        _identities = new(StringComparer.Ordinal);

    public string RegisterIdentity(GoogleIdentity identity)
    {
        var token = Guid.NewGuid().ToString("N");

        if (!_identities.TryAdd(token, identity))
        {
            throw new InvalidOperationException(
                "Unable to register test identity.");
        }

        return token;
    }

    public Task<GoogleIdentity?> ValidateAsync(
        string idToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _identities.TryGetValue(
            idToken,
            out var identity);

        return Task.FromResult<GoogleIdentity?>(identity);
    }
}
