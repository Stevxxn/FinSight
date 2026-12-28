using System.ComponentModel.DataAnnotations;
using System.IdentityModel.Tokens.Jwt;
using FinSight.Infrastructure.Identity.Configuration;
using Google.Apis.Auth;

namespace FinSight.Infrastructure.Identity.Google;

public sealed class GoogleTokenValidator(
    GoogleSettings settings)
    : IGoogleTokenValidator
{
    private const int MaximumTokenLength = 8192;

    public async Task<GoogleIdentity?> ValidateAsync(
        string idToken,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(idToken)
            || idToken.Length > MaximumTokenLength)
        {
            return null;
        }

        try
        {
            var validationSettings =
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = new[] { settings.ClientId }
                };

            var payload =
                await GoogleJsonWebSignature.ValidateAsync(
                    idToken,
                    validationSettings);

            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(payload.Subject)
                || payload.Subject.Length > 255
                || string.IsNullOrWhiteSpace(payload.Email)
                || payload.Email.Length > 254
                || !payload.EmailVerified
                || !new EmailAddressAttribute()
                    .IsValid(payload.Email))
            {
                return null;
            }

            // Read additional claims only after validating
            // the signature and standard token claims.
            var jwt = new JwtSecurityTokenHandler()
                .ReadJwtToken(idToken);

            var nonceClaims = jwt.Claims
                .Where(claim => claim.Type == "nonce")
                .Select(claim => claim.Value)
                .ToArray();

            if (nonceClaims.Length != 1
                || string.IsNullOrWhiteSpace(nonceClaims[0])
                || nonceClaims[0].Length > 128)
            {
                return null;
            }

            return new GoogleIdentity(
                payload.Subject,
                payload.Email,
                payload.EmailVerified,
                nonceClaims[0]);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
