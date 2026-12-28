
using System.Security.Cryptography;
using FinSight.Infrastructure.Identity.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class JwtSettingsTests
{
    private static JwtSettings CreateSettings()
    {
        return new JwtSettings(
            Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("invalid-base64!")]
    public void Constructor_RejectsInvalidKey(string? key)
    {
        Assert.Throws<InvalidOperationException>(
            () => new JwtSettings(key!));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(16)]
    [InlineData(31)]
    public void Constructor_RejectsShortKey(int size)
    {
        var key = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(size));

        Assert.Throws<InvalidOperationException>(
            () => new JwtSettings(key));
    }

    [Theory]
    [InlineData(32)]
    [InlineData(48)]
    [InlineData(64)]
    public void Constructor_AcceptsValidKey(int size)
    {
        var key = Convert.ToBase64String(
            RandomNumberGenerator.GetBytes(size));

        var settings = new JwtSettings(key);

        Assert.NotNull(settings);
    }

    [Fact]
    public void SigningCredentials_UseHs256()
    {
        var credentials = CreateSettings()
            .CreateSigningCredentials();

        Assert.Equal(
            SecurityAlgorithms.HmacSha256,
            credentials.Algorithm);

        Assert.True(credentials.Key.KeySize >= 256);
    }

    [Fact]
    public void ValidationParameters_RequireSignature()
    {
        var parameters = CreateSettings()
            .CreateValidationParameters();

        Assert.True(parameters.RequireSignedTokens);
        Assert.True(parameters.ValidateIssuerSigningKey);
        Assert.NotNull(parameters.IssuerSigningKey);

        Assert.Equal(
            SecurityAlgorithms.HmacSha256,
            Assert.Single(parameters.ValidAlgorithms));
    }

    [Fact]
    public void ValidationParameters_RequireIssuerAndAudience()
    {
        var parameters = CreateSettings()
            .CreateValidationParameters();

        Assert.True(parameters.ValidateIssuer);
        Assert.True(parameters.ValidateAudience);

        Assert.Equal("FinSight", parameters.ValidIssuer);
        Assert.Equal("FinSight.Api", parameters.ValidAudience);
    }

    [Fact]
    public void ValidationParameters_RequireExpiration()
    {
        var parameters = CreateSettings()
            .CreateValidationParameters();

        Assert.True(parameters.RequireExpirationTime);
        Assert.True(parameters.ValidateLifetime);

        Assert.Equal(
            TimeSpan.FromSeconds(30),
            parameters.ClockSkew);
    }

    [Fact]
    public void ValidationParameters_UseExpectedClaims()
    {
        var parameters = CreateSettings()
            .CreateValidationParameters();

        Assert.Equal("sub", parameters.NameClaimType);
        Assert.Equal("role", parameters.RoleClaimType);
        Assert.Equal("JWT", Assert.Single(parameters.ValidTypes));
    }

    [Fact]
    public void ValidationParameters_ReturnIndependentInstances()
    {
        var settings = CreateSettings();

        var first = settings.CreateValidationParameters();
        var second = settings.CreateValidationParameters();

        first.ValidateLifetime = false;

        Assert.NotSame(first, second);
        Assert.True(second.ValidateLifetime);
    }
}
