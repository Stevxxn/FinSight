
using System.Net;
using FinSight.Domain.Common;
using FinSight.Domain.Exceptions;
using FinSight.Infrastructure.Identity.Constants;

namespace FinSight.Infrastructure.Identity.Sessions;

public sealed class AuthenticationSession : BaseEntity
{
    public Guid UserId { get; private set; }

    public DateTime CreatedAtUtc { get; private set; }

    public DateTime ExpiresAtUtc { get; private set; }

    public DateTime LastActivityAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    public SessionRevocationReason? RevocationReason
    {
        get;
        private set;
    }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    private AuthenticationSession()
    {
    }

    public AuthenticationSession(
        Guid userId,
        DateTime createdAtUtc,
        string? ipAddress = null,
        string? userAgent = null)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException(
                "A valid user identifier is required.");
        }

        EnsureUtc(createdAtUtc);

        if (createdAtUtc >
            DateTime.MaxValue.Subtract(
                AuthenticationDefaults.SessionLifetime))
        {
            throw new DomainException(
                "The session creation date is out of range.");
        }

        UserId = userId;

        CreatedAtUtc = createdAtUtc;

        ExpiresAtUtc = createdAtUtc.Add(
            AuthenticationDefaults.SessionLifetime);

        LastActivityAtUtc = createdAtUtc;

        IpAddress = NormalizeIpAddress(ipAddress);

        UserAgent = NormalizeUserAgent(userAgent);
    }

    public bool IsExpired(DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        return utcNow >= ExpiresAtUtc;
    }

    public bool IsRevoked()
    {
        return RevokedAtUtc.HasValue;
    }

    public bool IsActive(DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        return !IsRevoked()
            && utcNow < ExpiresAtUtc;
    }

    public void RegisterActivity(DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        if (!IsActive(utcNow))
        {
            throw new DomainException(
                "Activity cannot be registered for an inactive session.");
        }

        if (utcNow < LastActivityAtUtc)
        {
            throw new DomainException(
                "Session activity cannot move backwards in time.");
        }

        LastActivityAtUtc = utcNow;
    }

    public void Revoke(
        SessionRevocationReason reason,
        DateTime utcNow)
    {
        EnsureValidTimestamp(utcNow);

        if (!Enum.IsDefined(reason))
        {
            throw new DomainException(
                "The session revocation reason is invalid.");
        }

        if (IsRevoked())
        {
            return;
        }

        if (utcNow < LastActivityAtUtc)
        {
            throw new DomainException(
                "Revocation cannot precede the last session activity.");
        }

        RevokedAtUtc = utcNow;

        RevocationReason = reason;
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

    private void EnsureValidTimestamp(DateTime timestamp)
    {
        EnsureUtc(timestamp);

        if (timestamp < CreatedAtUtc)
        {
            throw new DomainException(
                "The timestamp cannot precede session creation.");
        }
    }

    private static string? NormalizeIpAddress(
        string? ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress))
        {
            return null;
        }

        var normalized = ipAddress.Trim();

        if (normalized.Length >
            AuthenticationDefaults.MaximumIpAddressLength
            || normalized.Contains('%')
            || !IPAddress.TryParse(
                normalized,
                out var parsedAddress))
        {
            throw new DomainException(
                "The session IP address is invalid.");
        }

        return parsedAddress.ToString();
    }

    private static string? NormalizeUserAgent(
        string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
        {
            return null;
        }

        var normalized = userAgent.Trim();

        if (normalized.Length >
            AuthenticationDefaults.MaximumUserAgentLength)
        {
            throw new DomainException(
                "The session user agent exceeds the maximum length.");
        }

        if (normalized.Any(char.IsControl))
        {
            throw new DomainException(
                "The session user agent contains invalid characters.");
        }

        return normalized;
    }
}
