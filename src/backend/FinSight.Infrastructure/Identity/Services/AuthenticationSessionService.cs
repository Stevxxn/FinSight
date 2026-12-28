
using System.Net;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Persistence;

namespace FinSight.Infrastructure.Identity.Services;

public sealed class AuthenticationSessionService(
    FinSightDbContext context,
    RefreshTokenGenerator refreshTokenGenerator,
    IAccessTokenGenerator accessTokenGenerator,
    TimeProvider timeProvider)
{
    public async Task<AuthenticationResult> CreateAsync(
        AuthenticatedUser user,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        // Align timestamps with PostgreSQL microsecond precision.
        now = now.AddTicks(-(now.Ticks % 10));

        var session = new AuthenticationSession(
            user.Id,
            now,
            NormalizeIpAddress(ipAddress),
            NormalizeUserAgent(userAgent));

        var material = refreshTokenGenerator.Generate();

        var refreshToken = new RefreshToken(
            session,
            material.TokenHash,
            now);

        var accessToken = accessTokenGenerator.Generate(
            user.Id,
            session.Id,
            session.ExpiresAtUtc,
            user.Roles,
            now);

        context.AuthenticationSessions.Add(session);
        context.RefreshTokens.Add(refreshToken);

        await context.SaveChangesAsync(cancellationToken);

        return AuthenticationResult.Authenticated(
            user,
            accessToken,
            session.Id,
            material.RawToken,
            refreshToken.ExpiresAtUtc);
    }

    private static string? NormalizeIpAddress(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)
            || value.Contains('%')
            || !IPAddress.TryParse(value, out var address))
        {
            return null;
        }

        var normalized = address.ToString();

        return normalized.Length <=
            AuthenticationDefaults.MaximumIpAddressLength
                ? normalized
                : null;
    }

    private static string? NormalizeUserAgent(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var normalized = value.Trim();

        if (normalized.Length >
                AuthenticationDefaults.MaximumUserAgentLength
            || normalized.Any(char.IsControl))
        {
            return null;
        }

        return normalized;
    }
}
