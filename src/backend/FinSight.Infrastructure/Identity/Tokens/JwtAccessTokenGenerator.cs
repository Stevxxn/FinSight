using System.Globalization;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Constants;

namespace FinSight.Infrastructure.Identity.Tokens;

public sealed class JwtAccessTokenGenerator
    : IAccessTokenGenerator
{
    private readonly JwtSettings _settings;

    public JwtAccessTokenGenerator(JwtSettings settings)
    {
        _settings = settings;
    }

    public AccessTokenResult Generate(
        Guid userId,
        Guid sessionId,
        DateTime sessionExpiresAtUtc,
        IReadOnlyCollection<string> roles,
        DateTime utcNow)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException(
                "User identifier is required.",
                nameof(userId));
        }

        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException(
                "Session identifier is required.",
                nameof(sessionId));
        }

        if (utcNow.Kind != DateTimeKind.Utc ||
            sessionExpiresAtUtc.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException(
                "All timestamps must be UTC.");
        }

        if (sessionExpiresAtUtc <= utcNow)
        {
            throw new ArgumentException(
                "The authentication session has expired.");
        }

        ArgumentNullException.ThrowIfNull(roles);

        if (roles.Count == 0 ||
            roles.Any(role =>
                role != ApplicationRoles.User &&
                role != ApplicationRoles.Admin))
        {
            throw new ArgumentException(
                "Invalid application roles.",
                nameof(roles));
        }

        var maximumExpiration = utcNow.Add(
            AuthenticationDefaults.AccessTokenLifetime);

        var expiration =
            maximumExpiration < sessionExpiresAtUtc
                ? maximumExpiration
                : sessionExpiresAtUtc;

        var issuedAtSeconds =
            new DateTimeOffset(utcNow).ToUnixTimeSeconds();

        expiration = DateTimeOffset
            .FromUnixTimeSeconds(
                new DateTimeOffset(expiration).ToUnixTimeSeconds())
            .UtcDateTime;

        if (expiration <= utcNow)
        {
            throw new ArgumentException(
                "Insufficient session lifetime.");
        }

        var claims = new List<Claim>
        {
            new(
                JwtRegisteredClaimNames.Sub,
                userId.ToString()),

            new(
                JwtRegisteredClaimNames.Jti,
                Guid.NewGuid().ToString()),

            new("sid", sessionId.ToString()),

            new(
                JwtRegisteredClaimNames.Iat,
                issuedAtSeconds.ToString(
                    CultureInfo.InvariantCulture),
                ClaimValueTypes.Integer64)
        };

        foreach (var role in roles.Distinct(
                     StringComparer.Ordinal))
        {
            claims.Add(new Claim("role", role));
        }

        var token = new JwtSecurityToken(
            issuer: JwtSettings.Issuer,
            audience: JwtSettings.Audience,
            claims: claims,
            notBefore: utcNow,
            expires: expiration,
            signingCredentials:
                _settings.CreateSigningCredentials());

        var encodedToken =
            new JwtSecurityTokenHandler().WriteToken(token);

        return new AccessTokenResult(
            encodedToken,
            expiration);
    }
}
