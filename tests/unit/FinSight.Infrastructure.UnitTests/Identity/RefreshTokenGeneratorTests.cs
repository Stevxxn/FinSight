
using System.Security.Cryptography;
using System.Text;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Tokens;
using Microsoft.AspNetCore.WebUtilities;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class RefreshTokenGeneratorTests
{
    private readonly RefreshTokenGenerator _generator = new();

    private static string CreateValidToken()
    {
        return WebEncoders.Base64UrlEncode(
            new byte[32]);
    }

    // ==================================================
    // Token generation
    // ==================================================

    [Fact]
    public void Generate_ShouldReturnTokenMaterial()
    {
        var material = _generator.Generate();

        Assert.NotNull(material);
        Assert.False(string.IsNullOrWhiteSpace(material.RawToken));
        Assert.False(string.IsNullOrWhiteSpace(material.TokenHash));
    }

    [Fact]
    public void Generate_ShouldProduceExpectedTokenLength()
    {
        var material = _generator.Generate();

        Assert.Equal(
            43,
            material.RawToken.Length);

        Assert.Equal(
            AuthenticationDefaults.RefreshTokenEncodedLength,
            material.RawToken.Length);
    }

    [Fact]
    public void Generate_ShouldProduceExpectedHashLength()
    {
        var material = _generator.Generate();

        Assert.Equal(
            64,
            material.TokenHash.Length);

        Assert.Equal(
            AuthenticationDefaults.TokenHashLength,
            material.TokenHash.Length);
    }

    [Fact]
    public void Generate_ShouldProduceBase64UrlToken()
    {
        var material = _generator.Generate();

        Assert.Matches(
            @"^[A-Za-z0-9_-]{43}$",
            material.RawToken);
    }

    [Fact]
    public void Generate_ShouldProduceLowercaseHexadecimalHash()
    {
        var material = _generator.Generate();

        Assert.Matches(
            @"^[0-9a-f]{64}$",
            material.TokenHash);
    }

    [Fact]
    public void Generate_ShouldDecodeToThirtyTwoBytes()
    {
        var material = _generator.Generate();

        var decodedBytes =
            WebEncoders.Base64UrlDecode(
                material.RawToken);

        Assert.Equal(
            32,
            decodedBytes.Length);

        Assert.Equal(
            AuthenticationDefaults.RefreshTokenSizeInBytes,
            decodedBytes.Length);
    }

    [Fact]
    public void Generate_ShouldProduceValidTokenFormat()
    {
        var material = _generator.Generate();

        Assert.True(
            _generator.IsValidFormat(material.RawToken));
    }

    [Fact]
    public void Generate_ShouldProduceDistinctTokens()
    {
        const int sampleSize = 1000;

        var tokens = Enumerable
            .Range(0, sampleSize)
            .Select(_ => _generator.Generate().RawToken)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(sampleSize, tokens.Count);
    }

    // ==================================================
    // SHA-256 hashing
    // ==================================================

    [Fact]
    public void Hash_ShouldMatchGeneratedTokenHash()
    {
        var material = _generator.Generate();

        var calculatedHash =
            _generator.Hash(material.RawToken);

        Assert.Equal(
            material.TokenHash,
            calculatedHash);
    }

    [Fact]
    public void Hash_ShouldBeDeterministic()
    {
        var token = CreateValidToken();

        var firstHash = _generator.Hash(token);
        var secondHash = _generator.Hash(token);

        Assert.Equal(firstHash, secondHash);
    }

    [Fact]
    public void Hash_ShouldMatchIndependentSha256Calculation()
    {
        var token = CreateValidToken();

        var tokenBytes =
            Encoding.UTF8.GetBytes(token);

        var expectedHash =
            Convert.ToHexStringLower(
                SHA256.HashData(tokenBytes));

        var actualHash =
            _generator.Hash(token);

        Assert.Equal(
            expectedHash,
            actualHash);
    }

    [Fact]
    public void Hash_ShouldProduceDifferentHashesForDifferentTokens()
    {
        var firstToken =
            WebEncoders.Base64UrlEncode(
                new byte[32]);

        var secondBytes = new byte[32];
        secondBytes[0] = 1;

        var secondToken =
            WebEncoders.Base64UrlEncode(secondBytes);

        var firstHash =
            _generator.Hash(firstToken);

        var secondHash =
            _generator.Hash(secondToken);

        Assert.NotEqual(
            firstHash,
            secondHash);
    }

    [Fact]
    public void Hash_ShouldRejectNullToken()
    {
        Assert.Throws<ArgumentNullException>(() =>
            _generator.Hash(null!));
    }

    [Fact]
    public void Hash_ShouldRejectInvalidTokenFormat()
    {
        Assert.Throws<ArgumentException>(() =>
            _generator.Hash("invalid-token"));
    }

    // ==================================================
    // Base64Url format validation
    // ==================================================

    [Fact]
    public void IsValidFormat_ShouldAcceptCanonicalToken()
    {
        var token = CreateValidToken();

        Assert.True(
            _generator.IsValidFormat(token));
    }

    [Fact]
    public void IsValidFormat_ShouldRejectNullToken()
    {
        Assert.False(
            _generator.IsValidFormat(null));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void IsValidFormat_ShouldRejectBlankToken(
        string token)
    {
        Assert.False(
            _generator.IsValidFormat(token));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(42)]
    [InlineData(44)]
    [InlineData(100)]
    public void IsValidFormat_ShouldRejectInvalidLength(
        int length)
    {
        var token = new string('A', length);

        Assert.False(
            _generator.IsValidFormat(token));
    }

    [Theory]
    [InlineData('+')]
    [InlineData('/')]
    [InlineData('=')]
    [InlineData(' ')]
    [InlineData('\n')]
    [InlineData('ñ')]
    public void IsValidFormat_ShouldRejectInvalidCharacters(
        char character)
    {
        var characters =
            CreateValidToken().ToCharArray();

        characters[10] = character;

        var token = new string(characters);

        Assert.False(
            _generator.IsValidFormat(token));
    }

    [Fact]
    public void IsValidFormat_ShouldRejectNonCanonicalEncoding()
    {
        var canonicalToken =
            CreateValidToken();

        var nonCanonicalToken =
            canonicalToken[..^1] + "B";

        Assert.Equal(
            canonicalToken.Length,
            nonCanonicalToken.Length);

        Assert.False(
            _generator.IsValidFormat(nonCanonicalToken));
    }

    [Fact]
    public void IsValidFormat_ShouldAcceptUrlSafeSpecialCharacters()
    {
        var bytes = Enumerable
            .Repeat((byte)0xFF, 32)
            .ToArray();

        bytes[0] = 0xFB;

        var token =
            WebEncoders.Base64UrlEncode(bytes);

        Assert.Contains("-", token);
        Assert.Contains("_", token);

        Assert.True(
            _generator.IsValidFormat(token));
    }

    // ==================================================
    // Sensitive information protection
    // ==================================================

    [Fact]
    public void Generate_ShouldKeepRawTokenAndHashDifferent()
    {
        var material = _generator.Generate();

        Assert.NotEqual(
            material.RawToken,
            material.TokenHash);
    }

    [Fact]
    public void ToString_ShouldNotExposeRawToken()
    {
        var material = _generator.Generate();

        Assert.DoesNotContain(
            material.RawToken,
            material.ToString());
    }

    [Fact]
    public void ToString_ShouldRedactTokenMaterial()
    {
        var material = _generator.Generate();

        var representation =
            material.ToString();

        Assert.Equal(
            "[REDACTED REFRESH TOKEN MATERIAL]",
            representation);

        Assert.DoesNotContain(
            material.TokenHash,
            representation);
    }

    // ==================================================
    // Concurrent token generation
    // ==================================================

    [Fact]
    public async Task Generate_ShouldSupportConcurrentCalls()
    {
        const int sampleSize = 256;

        var tasks = Enumerable
            .Range(0, sampleSize)
            .Select(_ => Task.Run(() =>
                _generator.Generate()))
            .ToArray();

        var results =
            await Task.WhenAll(tasks);

        Assert.Equal(
            sampleSize,
            results.Length);

        Assert.All(results, material =>
        {
            Assert.True(
                _generator.IsValidFormat(
                    material.RawToken));

            Assert.Equal(
                material.TokenHash,
                _generator.Hash(material.RawToken));
        });
    }

    [Fact]
    public async Task Generate_ShouldProduceDistinctConcurrentTokensAndHashes()
    {
        const int sampleSize = 256;

        var tasks = Enumerable
            .Range(0, sampleSize)
            .Select(_ => Task.Run(() =>
                _generator.Generate()))
            .ToArray();

        var results =
            await Task.WhenAll(tasks);

        var uniqueTokens = results
            .Select(material => material.RawToken)
            .ToHashSet(StringComparer.Ordinal);

        var uniqueHashes = results
            .Select(material => material.TokenHash)
            .ToHashSet(StringComparer.Ordinal);

        Assert.Equal(
            sampleSize,
            uniqueTokens.Count);

        Assert.Equal(
            sampleSize,
            uniqueHashes.Count);
    }
}
