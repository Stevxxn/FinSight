
using FinSight.Domain.Common;
using FinSight.Domain.Exceptions;
using FinSight.Infrastructure.Identity.Constants;

namespace FinSight.Infrastructure.Identity.Sessions;

public sealed class RefreshToken : BaseEntity
{
    public Guid SessionId { get; private set; }

    public string TokenHash { get; private set; } = null!;

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime? ConsumedAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    private RefreshToken()
    {
    }

    public RefreshToken(
        AuthenticationSession session,
        string tokenHash,
        DateTime createdAtUtc)
    {
        ArgumentNullException.ThrowIfNull(session);

        EnsureUtc(createdAtUtc);

        if (!session.IsActive(createdAtUtc))
        {
            throw new DomainException(
                "A refresh token requires an active session.");
        }

        if (createdAtUtc < session.LastActivityAtUtc)
        {
            throw new DomainException(
                "Token creation cannot precede the last session activity.");
        }

        SessionId = session.Id;

        TokenHash = NormalizeTokenHash(tokenHash);

        CreatedAtUtc = createdAtUtc;

        var remainingSessionLifetime =
            session.ExpiresAtUtc - createdAtUtc;

        var tokenLifetime =
            remainingSessionLifetime <
            AuthenticationDefaults.RefreshTokenLifetime
                ? remainingSessionLifetime
                : AuthenticationDefaults.RefreshTokenLifetime;

        ExpiresAtUtc = createdAtUtc.Add(tokenLifetime);
    }

    public bool IsExpired(DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        return utcNow >= ExpiresAtUtc;
    }

    public bool IsConsumed()
    {
        return ConsumedAtUtc.HasValue;
    }

    public bool IsRevoked()
    {
        return RevokedAtUtc.HasValue;
    }

    public bool IsActive(DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        return !IsConsumed()
            && !IsRevoked()
            && utcNow < ExpiresAtUtc;
    }

    public void Consume(
        RefreshToken replacementToken,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(
            replacementToken);

        EnsureValidTimestamp(utcNow);

        if (!IsActive(utcNow))
        {
            throw new DomainException(
                "An inactive refresh token cannot be consumed.");
        }

        if (replacementToken.Id == Id)
        {
            throw new DomainException(
                "A refresh token cannot replace itself.");
        }

        if (replacementToken.SessionId != SessionId)
        {
            throw new DomainException(
                "The replacement token must belong to the same session.");
        }

        if (string.Equals(
            TokenHash,
            replacementToken.TokenHash,
            StringComparison.Ordinal))
        {
            throw new DomainException(
                "The replacement token must have a different hash.");
        }

        if (replacementToken.CreatedAtUtc != utcNow)
        {
            throw new DomainException(
                "The replacement token creation date is invalid.");
        }

        if (!replacementToken.IsActive(utcNow))
        {
            throw new DomainException(
                "The replacement token must be active.");
        }

        ConsumedAtUtc = utcNow;

        ReplacedByTokenId = replacementToken.Id;
    }

    public void Revoke(DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        if (IsRevoked())
        {
            return;
        }

        if (ConsumedAtUtc.HasValue
            && utcNow < ConsumedAtUtc.Value)
        {
            throw new DomainException(
                "Revocation cannot precede token consumption.");
        }

        RevokedAtUtc = utcNow;
    }

    private static string NormalizeTokenHash(
        string tokenHash)
    {
        if (string.IsNullOrWhiteSpace(tokenHash)
            || tokenHash.Length !=
                AuthenticationDefaults.TokenHashLength
            || !tokenHash.All(Uri.IsHexDigit))
        {
            throw new DomainException(
                "A valid SHA-256 token hash is required.");
        }

        return tokenHash.ToLowerInvariant();
    }

    private static void EnsureUtc(DateTime timestamp)
    {
        if (timestamp == default
            || timestamp.Kind != DateTimeKind.Utc)
        {
            throw new DomainException(
                "A valid UTC timestamp is required.");
        }
    }

    private void EnsureValidTimestamp(
        DateTime timestamp)
    {
        EnsureUtc(timestamp);

        if (timestamp < CreatedAtUtc)
        {
            throw new DomainException(
                "The timestamp cannot precede token creation.");
        }
    }
}
