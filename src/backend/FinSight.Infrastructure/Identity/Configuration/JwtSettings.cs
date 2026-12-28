using Microsoft.IdentityModel.Tokens;

namespace FinSight.Infrastructure.Identity.Configuration;

public sealed class JwtSettings
{
    private readonly SymmetricSecurityKey _signingKey;

    public const string Issuer = "FinSight";

    public const string Audience = "FinSight.Api";

    public static readonly TimeSpan ClockSkew =
        TimeSpan.FromSeconds(30);

    public JwtSettings(string signingKeyBase64)
    {
        if (string.IsNullOrWhiteSpace(signingKeyBase64))
        {
            throw new InvalidOperationException(
                "The JWT signing key is not configured.");
        }

        byte[] keyBytes;

        try
        {
            keyBytes = Convert.FromBase64String(
                signingKeyBase64);
        }
        catch (FormatException)
        {
            throw new InvalidOperationException(
                "The JWT signing key must be valid Base64.");
        }

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException(
                "The JWT signing key must contain at least 256 bits.");
        }

        _signingKey = new SymmetricSecurityKey(keyBytes);
    }

    public SigningCredentials CreateSigningCredentials()
    {
        return new SigningCredentials(
            _signingKey,
            SecurityAlgorithms.HmacSha256);
    }

    public TokenValidationParameters CreateValidationParameters()
    {
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,

            ValidateAudience = true,
            ValidAudience = Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = _signingKey,

            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidateLifetime = true,

            ValidAlgorithms =
            [
                SecurityAlgorithms.HmacSha256
            ],

            ValidTypes = ["JWT"],

            ClockSkew = ClockSkew,

            NameClaimType = "sub",
            RoleClaimType = "role"
        };
    }
}
