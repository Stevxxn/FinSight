
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Tokens;
using Microsoft.IdentityModel.Tokens;

namespace FinSight.Infrastructure.UnitTests.Identity;

public sealed class JwtAccessTokenGeneratorTests
{
    private readonly JwtSettings _settings;
    private readonly JwtAccessTokenGenerator _generator;

    private readonly Guid _userId = Guid.NewGuid();
    private readonly Guid _sessionId = Guid.NewGuid();

    private readonly DateTime _now =
        DateTimeOffset.FromUnixTimeSeconds(
            DateTimeOffset.UtcNow.ToUnixTimeSeconds())
        .UtcDateTime;

    public JwtAccessTokenGeneratorTests()
    {
        _settings = new JwtSettings(
            Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32)));

        _generator = new JwtAccessTokenGenerator(_settings);
    }

    private AccessTokenResult Generate(
        IReadOnlyCollection<string>? roles = null)
    {
        return _generator.Generate(
            _userId,
            _sessionId,
            _now.AddDays(30),
            roles ?? [ApplicationRoles.User],
            _now);
    }

    private ClaimsPrincipal Validate(
        string token,
        TokenValidationParameters? parameters = null)
    {
        var handler = new JwtSecurityTokenHandler
        {
            MapInboundClaims = false
        };

        return handler.ValidateToken(
            token,
            parameters ?? _settings.CreateValidationParameters(),
            out _);
    }

    [Fact]
    public void Generate_ReturnsBearerToken()
    {
        var result = Generate();

        Assert.Equal("Bearer", result.TokenType);
        Assert.False(string.IsNullOrWhiteSpace(result.AccessToken));
        Assert.Equal(3, result.AccessToken.Split('.').Length);
    }

    [Fact]
    public void Generate_UsesExpectedAlgorithmAndType()
    {
        var token = new JwtSecurityTokenHandler()
            .ReadJwtToken(Generate().AccessToken);

        Assert.Equal("HS256", token.Header.Alg);
        Assert.Equal("JWT", token.Header.Typ);
    }

    [Fact]
    public void Generate_IncludesRequiredClaims()
    {
        var principal = Validate(Generate().AccessToken);

        Assert.Equal(
            _userId.ToString(),
            principal.FindFirst("sub")?.Value);

        Assert.Equal(
            _sessionId.ToString(),
            principal.FindFirst("sid")?.Value);

        Assert.True(Guid.TryParse(
            principal.FindFirst("jti")?.Value,
            out var tokenId));

        Assert.NotEqual(Guid.Empty, tokenId);

        Assert.NotNull(principal.FindFirst("iat"));
        Assert.NotNull(principal.FindFirst("nbf"));
        Assert.NotNull(principal.FindFirst("exp"));

        Assert.Equal(
            JwtSettings.Issuer,
            principal.FindFirst("iss")?.Value);

        Assert.Equal(
            JwtSettings.Audience,
            principal.FindFirst("aud")?.Value);
    }

    [Fact]
    public void Generate_UsesFifteenMinuteLifetime()
    {
        var result = Generate();

        Assert.Equal(
            _now.AddMinutes(15),
            result.ExpiresAtUtc);
    }

    [Fact]
    public void Generate_ExpirationMatchesJwt()
    {
        var result = Generate();

        var token = new JwtSecurityTokenHandler()
            .ReadJwtToken(result.AccessToken);

        Assert.Equal(result.ExpiresAtUtc, token.ValidTo);
        Assert.Equal(_now, token.ValidFrom);
    }

    [Fact]
    public void Generate_DoesNotExceedSessionExpiration()
    {
        var expiration = _now.AddMinutes(3);

        var result = _generator.Generate(
            _userId,
            _sessionId,
            expiration,
            [ApplicationRoles.User],
            _now);

        Assert.Equal(expiration, result.ExpiresAtUtc);
    }

    [Fact]
    public void Generate_CreatesUniqueTokenIdentifiers()
    {
        var first = Validate(Generate().AccessToken);
        var second = Validate(Generate().AccessToken);

        Assert.NotEqual(
            first.FindFirst("jti")?.Value,
            second.FindFirst("jti")?.Value);
    }

    [Fact]
    public void Generate_IncludesUserRole()
    {
        var principal = Validate(Generate().AccessToken);

        Assert.True(principal.IsInRole(ApplicationRoles.User));
        Assert.False(principal.IsInRole(ApplicationRoles.Admin));
    }

    [Fact]
    public void Generate_SupportsMultipleRoles()
    {
        var result = Generate(
            [ApplicationRoles.User, ApplicationRoles.Admin]);

        var principal = Validate(result.AccessToken);

        Assert.True(principal.IsInRole(ApplicationRoles.User));
        Assert.True(principal.IsInRole(ApplicationRoles.Admin));
    }

    [Fact]
    public void Generate_RemovesDuplicateRoles()
    {
        var result = Generate(
            [ApplicationRoles.User, ApplicationRoles.User]);

        var principal = Validate(result.AccessToken);

        Assert.Single(principal.FindAll("role"));
    }

    [Fact]
    public void Generate_RejectsEmptyUserId()
    {
        Assert.Throws<ArgumentException>(() =>
            _generator.Generate(
                Guid.Empty,
                _sessionId,
                _now.AddDays(30),
                [ApplicationRoles.User],
                _now));
    }

    [Fact]
    public void Generate_RejectsEmptySessionId()
    {
        Assert.Throws<ArgumentException>(() =>
            _generator.Generate(
                _userId,
                Guid.Empty,
                _now.AddDays(30),
                [ApplicationRoles.User],
                _now));
    }

    [Fact]
    public void Generate_RejectsNonUtcTimestamp()
    {
        Assert.Throws<ArgumentException>(() =>
            _generator.Generate(
                _userId,
                _sessionId,
                _now.AddDays(30),
                [ApplicationRoles.User],
                DateTime.SpecifyKind(
                    _now,
                    DateTimeKind.Unspecified)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Generate_RejectsExpiredSession(int minutes)
    {
        Assert.Throws<ArgumentException>(() =>
            _generator.Generate(
                _userId,
                _sessionId,
                _now.AddMinutes(minutes),
                [ApplicationRoles.User],
                _now));
    }

    [Fact]
    public void Generate_RejectsEmptyRoles()
    {
        Assert.Throws<ArgumentException>(
            () => Generate([]));
    }

    [Theory]
    [InlineData("SuperAdmin")]
    [InlineData("admin")]
    [InlineData("")]
    public void Generate_RejectsUnknownRoles(string role)
    {
        Assert.Throws<ArgumentException>(
            () => Generate([role]));
    }

    [Fact]
    public void Validation_AcceptsValidToken()
    {
        var principal = Validate(Generate().AccessToken);

        Assert.True(principal.Identity?.IsAuthenticated);
    }

    [Fact]
    public void Validation_RejectsWrongSigningKey()
    {
        var otherSettings = new JwtSettings(
            Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32)));

        Assert.ThrowsAny<SecurityTokenException>(() =>
            Validate(
                Generate().AccessToken,
                otherSettings.CreateValidationParameters()));
    }

    [Fact]
    public void Validation_RejectsWrongIssuer()
    {
        var parameters = _settings.CreateValidationParameters();

        parameters.ValidIssuer = "AnotherIssuer";

        Assert.ThrowsAny<SecurityTokenException>(() =>
            Validate(Generate().AccessToken, parameters));
    }

    [Fact]
    public void Validation_RejectsWrongAudience()
    {
        var parameters = _settings.CreateValidationParameters();

        parameters.ValidAudience = "AnotherApi";

        Assert.ThrowsAny<SecurityTokenException>(() =>
            Validate(Generate().AccessToken, parameters));
    }

    [Fact]
    public void Validation_RejectsExpiredToken()
    {
        var issuedAt = _now.AddHours(-1);

        var result = _generator.Generate(
            _userId,
            _sessionId,
            _now.AddDays(1),
            [ApplicationRoles.User],
            issuedAt);

        Assert.Throws<SecurityTokenExpiredException>(
            () => Validate(result.AccessToken));
    }

    [Fact]
    public void Validation_RejectsFutureToken()
    {
        var issuedAt = _now.AddHours(1);

        var result = _generator.Generate(
            _userId,
            _sessionId,
            _now.AddDays(1),
            [ApplicationRoles.User],
            issuedAt);

        Assert.Throws<SecurityTokenNotYetValidException>(
            () => Validate(result.AccessToken));
    }

    [Fact]
    public void Validation_RejectsTamperedSignature()
    {
        var parts = Generate().AccessToken.Split('.');

        var signature = Base64UrlEncoder.DecodeBytes(parts[2]);

        signature[0] ^= 0x01;

        parts[2] = Base64UrlEncoder.Encode(signature);

        var tampered = string.Join(".", parts);

        Assert.ThrowsAny<SecurityTokenException>(
            () => Validate(tampered));
    }

    [Fact]
    public void Validation_RejectsUnsignedToken()
    {
        var token = new JwtSecurityToken(
            issuer: JwtSettings.Issuer,
            audience: JwtSettings.Audience,
            claims: [new Claim("sub", _userId.ToString())],
            notBefore: _now,
            expires: _now.AddMinutes(15));

        var encoded = new JwtSecurityTokenHandler()
            .WriteToken(token);

        Assert.ThrowsAny<SecurityTokenException>(
            () => Validate(encoded));
    }

    [Fact]
    public void Validation_RejectsUnexpectedAlgorithm()
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(
                RandomNumberGenerator.GetBytes(64)),
            SecurityAlgorithms.HmacSha512);

        var token = new JwtSecurityToken(
            issuer: JwtSettings.Issuer,
            audience: JwtSettings.Audience,
            notBefore: _now,
            expires: _now.AddMinutes(15),
            signingCredentials: credentials);

        var encoded = new JwtSecurityTokenHandler()
            .WriteToken(token);

        var parameters = _settings.CreateValidationParameters();

        parameters.IssuerSigningKey = credentials.Key;

        Assert.ThrowsAny<SecurityTokenException>(
            () => Validate(encoded, parameters));
    }

    [Fact]
    public void Result_ToString_DoesNotExposeToken()
    {
        var result = Generate();

        Assert.DoesNotContain(
            result.AccessToken,
            result.ToString());
    }
}
