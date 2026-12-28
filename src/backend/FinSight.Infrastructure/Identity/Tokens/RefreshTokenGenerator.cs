
using System.Security.Cryptography;
using System.Text;
using FinSight.Infrastructure.Identity.Constants;
using Microsoft.AspNetCore.WebUtilities;

namespace FinSight.Infrastructure.Identity.Tokens;

public sealed class RefreshTokenGenerator
{
    public RefreshTokenMaterial Generate()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(
            AuthenticationDefaults.RefreshTokenSizeInBytes);

        try
        {
            var rawToken =
                WebEncoders.Base64UrlEncode(randomBytes);

            var tokenHash = Hash(rawToken);

            return new RefreshTokenMaterial(
                rawToken,
                tokenHash);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(
                randomBytes);
        }
    }

    public string Hash(string rawToken)
    {
        ArgumentNullException.ThrowIfNull(rawToken);

        if (!IsValidFormat(rawToken))
        {
            throw new ArgumentException(
                "The refresh token format is invalid.",
                nameof(rawToken));
        }

        var tokenBytes = Encoding.UTF8.GetBytes(
            rawToken);

        try
        {
            var hashBytes = SHA256.HashData(
                tokenBytes);

            try
            {
                return Convert.ToHexStringLower(
                    hashBytes);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(
                    hashBytes);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(
                tokenBytes);
        }
    }

    public bool IsValidFormat(string? rawToken)
    {
        if (string.IsNullOrEmpty(rawToken)
            || rawToken.Length !=
                AuthenticationDefaults.RefreshTokenEncodedLength)
        {
            return false;
        }

        foreach (var character in rawToken)
        {
            if (!IsBase64UrlCharacter(character))
            {
                return false;
            }
        }

        byte[]? decodedBytes = null;

        try
        {
            decodedBytes =
                WebEncoders.Base64UrlDecode(rawToken);

            return decodedBytes.Length ==
                AuthenticationDefaults.RefreshTokenSizeInBytes
                && string.Equals(
                    WebEncoders.Base64UrlEncode(decodedBytes),
                    rawToken,
                    StringComparison.Ordinal);
        }
        catch (FormatException)
        {
            return false;
        }
        finally
        {
            if (decodedBytes is not null)
            {
                CryptographicOperations.ZeroMemory(
                    decodedBytes);
            }
        }
    }

    private static bool IsBase64UrlCharacter(
        char character)
    {
        return character is >= 'A' and <= 'Z'
            or >= 'a' and <= 'z'
            or >= '0' and <= '9'
            or '-'
            or '_';
    }
}
