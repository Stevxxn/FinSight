
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Api.Controllers;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Google;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class GoogleAuthenticationApiTests
    : IntegrationTestBase
{
    private const string Email =
        "google-api-user@example.test";

    private const string Subject =
        "google-api-test-subject";

    private const string ChallengeCookie =
        "__Secure-FinSight.GoogleChallenge";

    private const string RefreshCookie =
        "__Secure-FinSight.RefreshToken";

    private readonly FakeGoogleTokenValidator _validator = new();

    public GoogleAuthenticationApiTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<WebApplication> CreateApplicationAsync()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = "Testing"
            });

        builder.Configuration.Sources.Clear();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    Fixture.GetConnectionString(),

                ["Jwt:SigningKeyBase64"] =
                    Convert.ToBase64String(
                        RandomNumberGenerator.GetBytes(32)),

                ["Google:ClientId"] =
                    "123456789-finsight-test.apps.googleusercontent.com"
            });

        builder.WebHost.UseTestServer();

        builder.Services
            .AddControllers()
            .AddApplicationPart(
                typeof(GoogleAuthController).Assembly);

        builder.Services.AddInfrastructure(
            builder.Configuration);

        builder.Services.AddFinSightJwtAuthentication(
            builder.Configuration);

        builder.Services.AddFinSightGoogleAuthentication(
            builder.Configuration);

        builder.Services.RemoveAll<IGoogleTokenValidator>();

        builder.Services.AddSingleton<IGoogleTokenValidator>(
            _validator);

        var app = builder.Build();

        await using (var scope =
            app.Services.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>();

            await initializer.InitializeAsync();
        }

        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        await app.StartAsync();

        return app;
    }

    private static HttpClient CreateClient(
        WebApplication app)
    {
        var client = app.GetTestClient();

        client.BaseAddress = new Uri("https://localhost");

        return client;
    }

    private static async Task<JsonElement> ReadJsonAsync(
        HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return document.RootElement.Clone();
    }

    private static string GetCookieHeader(
        HttpResponseMessage response,
        string cookieName)
    {
        return Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                cookieName + "=",
                StringComparison.Ordinal));
    }

    private static string GetCookieValue(
        HttpResponseMessage response,
        string cookieName)
    {
        return GetCookieHeader(response, cookieName)
            .Split(';')[0][(cookieName.Length + 1)..];
    }

    private async Task<(string Token, string Binding)>
        PrepareLoginAsync(
            HttpClient client,
            string email = Email,
            string subject = Subject,
            bool emailVerified = true)
    {
        using var response = await client.PostAsync(
            "/api/auth/google/challenge",
            null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        var nonce = json.GetProperty("nonce").GetString()!;

        var binding = GetCookieValue(
            response,
            ChallengeCookie);

        var token = _validator.RegisterIdentity(
            new GoogleIdentity(
                subject,
                email,
                emailVerified,
                nonce));

        return (token, binding);
    }

    private static async Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string token,
        string? binding)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/google");

        request.Content = JsonContent.Create(
            new { idToken = token });

        if (binding is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "Cookie",
                $"{ChallengeCookie}={binding}");
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Challenge_ReturnsNonceAndExpiration()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await client.PostAsync(
            "/api/auth/google/challenge",
            null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        var nonce = json.GetProperty("nonce").GetString();

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        Assert.True(generator.IsValidFormat(nonce));

        var expiresAt = json
            .GetProperty("expiresAtUtc")
            .GetDateTime();

        Assert.True(expiresAt > DateTime.UtcNow);

        Assert.True(
            expiresAt <= DateTime.UtcNow.AddMinutes(5));

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Challenge_CookieHasSecurityAttributes()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await client.PostAsync(
            "/api/auth/google/challenge",
            null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cookie = GetCookieHeader(
            response,
            ChallengeCookie);

        var attributes = cookie.Split(';')
            .Skip(1)
            .Select(value => value.Trim().ToLowerInvariant())
            .ToArray();

        Assert.Contains("httponly", attributes);
        Assert.Contains("secure", attributes);
        Assert.Contains("samesite=strict", attributes);
        Assert.Contains("path=/api/auth/google", attributes);

        Assert.Contains(
            attributes,
            value => value.StartsWith("expires="));
    }

    [Fact]
    public async Task Challenge_DoesNotExposeBindingInJson()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await client.PostAsync(
            "/api/auth/google/challenge",
            null);

        var binding = GetCookieValue(
            response,
            ChallengeCookie);

        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(binding, body);

        var json = await ReadJsonAsync(response);

        Assert.False(
            json.TryGetProperty("browserBinding", out _));

        Assert.False(
            json.TryGetProperty("nonceHash", out _));

        Assert.False(
            json.TryGetProperty("browserBindingHash", out _));
    }

    [Fact]
    public async Task Login_ValidIdentity_ReturnsAccessToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.False(string.IsNullOrWhiteSpace(
            json.GetProperty("accessToken").GetString()));

        Assert.Equal(
            "Bearer",
            json.GetProperty("tokenType").GetString());

        Assert.NotEqual(
            Guid.Empty,
            json.GetProperty("sessionId").GetGuid());

        var user = json.GetProperty("user");

        Assert.Equal(
            Email,
            user.GetProperty("email").GetString());

        var roles = user.GetProperty("roles")
            .EnumerateArray()
            .Select(role => role.GetString())
            .ToArray();

        Assert.Equal("User", Assert.Single(roles));

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Login_RefreshCookieHasSecurityAttributes()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cookie = GetCookieHeader(
            response,
            RefreshCookie);

        var attributes = cookie.Split(';')
            .Skip(1)
            .Select(value => value.Trim().ToLowerInvariant())
            .ToArray();

        Assert.Contains("httponly", attributes);
        Assert.Contains("secure", attributes);
        Assert.Contains("samesite=strict", attributes);
        Assert.Contains("path=/api/auth", attributes);

        Assert.Contains(
            attributes,
            value => value.StartsWith("expires="));
    }

    [Fact]
    public async Task Login_ClearsChallengeCookie()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var cookie = GetCookieHeader(
            response,
            ChallengeCookie);

        Assert.Equal(
            string.Empty,
            GetCookieValue(response, ChallengeCookie));

        Assert.Contains(
            "path=/api/auth/google",
            cookie.ToLowerInvariant());

        Assert.Contains(
            "expires=",
            cookie.ToLowerInvariant());
    }

    [Fact]
    public async Task Login_DoesNotExposeRefreshTokenInJson()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var refreshToken = GetCookieValue(
            response,
            RefreshCookie);

        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(refreshToken, body);
        Assert.DoesNotContain(challenge.Binding, body);
        Assert.DoesNotContain(challenge.Token, body);

        var json = await ReadJsonAsync(response);

        Assert.False(
            json.TryGetProperty("refreshToken", out _));

        Assert.False(
            json.GetProperty("user")
                .TryGetProperty("passwordHash", out _));
    }

    [Fact]
    public async Task Login_PersistsAccountSessionAndTokenHash()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var rawToken = GetCookieValue(
            response,
            RefreshCookie);

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        var login = await context.UserLogins.SingleAsync();

        var session = await context
            .AuthenticationSessions.SingleAsync();

        var refreshToken = await context
            .RefreshTokens.SingleAsync();

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        Assert.Null(user.PasswordHash);
        Assert.Equal("Google", login.LoginProvider);
        Assert.Equal(Subject, login.ProviderKey);
        Assert.Equal(user.Id, login.UserId);
        Assert.Equal(user.Id, session.UserId);
        Assert.Equal(session.Id, refreshToken.SessionId);

        Assert.Equal(
            generator.Hash(rawToken),
            refreshToken.TokenHash);

        Assert.Empty(
            await context.GoogleAuthenticationChallenges
                .ToListAsync());
    }

    [Fact]
    public async Task Login_InvalidToken_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            "invalid-token",
            challenge.Binding);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(
            "GoogleAuthenticationFailed",
            json.GetProperty("code").GetString());

        await using var context = CreateDbContext();

        Assert.Empty(await context.Users.ToListAsync());

        Assert.Empty(
            await context.AuthenticationSessions.ToListAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-binding")]
    public async Task Login_InvalidBinding_ReturnsUnauthorized(
        string? binding)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            binding);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        await using var context = CreateDbContext();

        Assert.Empty(await context.Users.ToListAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Login_EmptyToken_ReturnsBadRequest(
        string token)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await LoginAsync(
            client,
            token,
            null);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_OversizedToken_ReturnsBadRequest()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await LoginAsync(
            client,
            new string('a', 8193),
            null);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_UnverifiedEmail_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(
            client,
            emailVerified: false);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Login_ReplayedChallenge_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var first = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        using var second = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            second.StatusCode);

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task Login_DuplicateLocalEmail_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var registration = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = Email,
                password = "Mi perro viaja por Marte"
            });

        Assert.Equal(
            HttpStatusCode.Created,
            registration.StatusCode);

        var challenge = await PrepareLoginAsync(client);

        using var response = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(
            "GoogleAuthenticationFailed",
            json.GetProperty("code").GetString());

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        Assert.Empty(await context.UserLogins.ToListAsync());

        Assert.Empty(
            await context.AuthenticationSessions.ToListAsync());
    }

    [Fact]
    public async Task Login_MultipleDevices_CreateSeparateSessions()
    {
        await using var app = await CreateApplicationAsync();

        using var firstClient = CreateClient(app);
        using var secondClient = CreateClient(app);

        var firstChallenge = await PrepareLoginAsync(
            firstClient);

        var secondChallenge = await PrepareLoginAsync(
            secondClient);

        using var first = await LoginAsync(
            firstClient,
            firstChallenge.Token,
            firstChallenge.Binding);

        using var second = await LoginAsync(
            secondClient,
            secondChallenge.Token,
            secondChallenge.Binding);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var firstJson = await ReadJsonAsync(first);
        var secondJson = await ReadJsonAsync(second);

        Assert.Equal(
            firstJson.GetProperty("user")
                .GetProperty("id").GetGuid(),
            secondJson.GetProperty("user")
                .GetProperty("id").GetGuid());

        Assert.NotEqual(
            firstJson.GetProperty("sessionId").GetGuid(),
            secondJson.GetProperty("sessionId").GetGuid());

        Assert.NotEqual(
            GetCookieValue(first, RefreshCookie),
            GetCookieValue(second, RefreshCookie));

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        Assert.Equal(
            2,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task Login_AccessTokenCanAccessProtectedEndpoint()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        using var login = await LoginAsync(
            client,
            challenge.Token,
            challenge.Binding);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var loginJson = await ReadJsonAsync(login);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                loginJson.GetProperty("accessToken").GetString());

        using var response = await client.GetAsync(
            "/api/auth/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var profile = await ReadJsonAsync(response);

        Assert.Equal(
            Email,
            profile.GetProperty("email").GetString());

        Assert.Equal(
            loginJson.GetProperty("user")
                .GetProperty("id").GetGuid(),
            profile.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Me_GoogleTokenIsNotFinSightAccessToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var challenge = await PrepareLoginAsync(client);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                challenge.Token);

        using var response = await client.GetAsync(
            "/api/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
