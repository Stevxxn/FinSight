using FinSight.Application.Authentication.Contracts;

namespace FinSight.Application.Authentication.Interfaces;

public interface IAccessTokenGenerator
{
    AccessTokenResult Generate(
        Guid userId,
        Guid sessionId,
        DateTime sessionExpiresAtUtc,
        IReadOnlyCollection<string> roles,
        DateTime utcNow);
}
