
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Api.Controllers;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class SessionManagementApiTests : IntegrationTestBase
{
    private const string Email =
        "session-security@example.test";

    private const string OtherEmail =
        "other-session@example.test";

    private const string Password =
        "Mi perro viaja por Marte";

    private const string CookieName =
        "__Secure-FinSight.RefreshToken";

    public SessionManagementApiTests(PostgreSqlFixture fixture)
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

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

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
            .AddApplicationPart(typeof(AuthController).Assembly);

        builder.Services.AddInfrastructure(
            builder.Configuration);

        builder.Services.AddFinSightJwtAuthentication(
            builder.Configuration);

        builder.Services.AddFinSightGoogleAuthentication(
            builder.Configuration);

        var app = builder.Build();

        await using (var scope = app.Services.CreateAsyncScope())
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

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();

        client.BaseAddress = new Uri("https://localhost");

        return client;
    }

    private static async Task RegisterAsync(
        HttpClient client,
        string email = Email)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);
    }

    private sealed record LoginData(
        Guid SessionId,
        string AccessToken,
        string RefreshToken);

    private static async Task<LoginData> LoginAsync(
        HttpClient client,
        string email = Email)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email,
                password = Password
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                CookieName + "=",
                StringComparison.Ordinal));

        return new LoginData(
            json.GetProperty("sessionId").GetGuid(),
            json.GetProperty("accessToken").GetString()!,
            cookie.Split(';')[0][(CookieName.Length + 1)..]);
    }

    private static async Task<JsonElement> ReadJsonAsync(
        HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return document.RootElement.Clone();
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? accessToken = null)
    {
        using var request = new HttpRequestMessage(
            method,
            path);

        if (accessToken is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    accessToken);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> RefreshAsync(
        HttpClient client,
        string refreshToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/refresh");

        request.Headers.TryAddWithoutValidation(
            "Cookie",
            $"{CookieName}={refreshToken}");

        request.Headers.TryAddWithoutValidation(
            "X-FinSight-Request",
            "refresh");

        return await client.SendAsync(request);
    }

    private static void AssertRefreshCookieDeleted(
        HttpResponseMessage response)
    {
        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                CookieName + "=",
                StringComparison.Ordinal));

        Assert.Equal(
            CookieName + "=",
            cookie.Split(';')[0]);

        var attributes = cookie
            .Split(';')
            .Skip(1)
            .Select(value => value.Trim().ToLowerInvariant())
            .ToArray();

        Assert.Contains("secure", attributes);
        Assert.Contains("httponly", attributes);
        Assert.Contains("samesite=strict", attributes);
        Assert.Contains("path=/api/auth", attributes);

        var expiration = Assert.Single(
            attributes,
            value => value.StartsWith("expires="));

        Assert.True(
            DateTimeOffset.TryParse(
                expiration["expires=".Length..],
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,
                out var expiresAt));

        Assert.True(expiresAt < DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task GetSessions_ReturnsCurrentSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/sessions",
            login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        var session = Assert.Single(
            json.EnumerateArray().ToArray());

        Assert.Equal(
            login.SessionId,
            session.GetProperty("id").GetGuid());

        Assert.True(
            session.GetProperty("isCurrent").GetBoolean());
    }

    [Fact]
    public async Task GetSessions_IdentifiesOnlyOneCurrentSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/sessions",
            second.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var sessions = (await ReadJsonAsync(response))
            .EnumerateArray()
            .ToArray();

        Assert.Equal(2, sessions.Length);

        var current = Assert.Single(
            sessions,
            session => session
                .GetProperty("isCurrent").GetBoolean());

        Assert.Equal(
            second.SessionId,
            current.GetProperty("id").GetGuid());

        Assert.Contains(
            sessions,
            session => session.GetProperty("id").GetGuid()
                == first.SessionId);
    }

    [Fact]
    public async Task GetSessions_DoesNotExposeOtherUsersSessions()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);
        await RegisterAsync(client, OtherEmail);

        var first = await LoginAsync(client);
        var other = await LoginAsync(client, OtherEmail);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/sessions",
            first.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var sessions = (await ReadJsonAsync(response))
            .EnumerateArray()
            .ToArray();

        var session = Assert.Single(sessions);

        Assert.Equal(
            first.SessionId,
            session.GetProperty("id").GetGuid());

        Assert.DoesNotContain(
            sessions,
            item => item.GetProperty("id").GetGuid()
                == other.SessionId);
    }

    [Fact]
    public async Task GetSessions_DoesNotExposeSensitiveTokens()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/sessions",
            login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var body = await response.Content.ReadAsStringAsync();

        await using var context = CreateDbContext();

        var stored = await context.RefreshTokens.SingleAsync();

        Assert.DoesNotContain(login.RefreshToken, body);
        Assert.DoesNotContain(login.AccessToken, body);
        Assert.DoesNotContain(stored.TokenHash, body);

        var session = Assert.Single(
            (await ReadJsonAsync(response))
                .EnumerateArray().ToArray());

        var expectedProperties = new[]
        {
            "createdAtUtc",
            "expiresAtUtc",
            "id",
            "ipAddress",
            "isCurrent",
            "lastActivityAtUtc",
            "userAgent"
        };

        var actualProperties = session
            .EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(expectedProperties, actualProperties);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Logout_RevokesCurrentSessionAndDeletesCookie()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        AssertRefreshCookieDeleted(response);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.NotNull(session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            session.RevocationReason);

        var token = await context.RefreshTokens.SingleAsync();

        Assert.NotNull(token.RevokedAtUtc);
    }

    [Fact]
    public async Task Logout_InvalidatesAccessTokenImmediately()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);
    }

    [Fact]
    public async Task Logout_InvalidatesRefreshToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var refresh = await RefreshAsync(
            client,
            login.RefreshToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            refresh.StatusCode);
    }

    [Fact]
    public async Task Logout_PreservesOtherDeviceSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout",
            first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            second.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var refresh = await RefreshAsync(
            client,
            second.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task LogoutAll_RevokesEveryOwnedSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);
        var third = await LoginAsync(client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout-all",
            first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        AssertRefreshCookieDeleted(logout);

        foreach (var login in new[] { first, second, third })
        {
            using var me = await SendAsync(
                client,
                HttpMethod.Get,
                "/api/auth/me",
                login.AccessToken);

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                me.StatusCode);

            using var refresh = await RefreshAsync(
                client,
                login.RefreshToken);

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                refresh.StatusCode);
        }

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(3, sessions.Count);

        Assert.All(sessions, session =>
        {
            Assert.NotNull(session.RevokedAtUtc);

            Assert.Equal(
                SessionRevocationReason.UserLogoutAll,
                session.RevocationReason);
        });

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(3, tokens.Count);

        Assert.All(
            tokens,
            token => Assert.NotNull(token.RevokedAtUtc));
    }

    [Fact]
    public async Task LogoutAll_DoesNotRevokeOtherUsersSessions()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);
        await RegisterAsync(client, OtherEmail);

        var first = await LoginAsync(client);
        var other = await LoginAsync(client, OtherEmail);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout-all",
            first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            other.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var refresh = await RefreshAsync(
            client,
            other.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task RevokeSession_CurrentSessionDeletesCookie()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/auth/sessions/{login.SessionId}",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        AssertRefreshCookieDeleted(response);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.NotNull(session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserSessionRevocation,
            session.RevocationReason);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);
    }

    [Fact]
    public async Task RevokeSession_OtherDevicePreservesCurrentSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/auth/sessions/{second.SessionId}",
            first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        Assert.False(
            response.Headers.Contains("Set-Cookie"));

        using var current = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            first.AccessToken);

        Assert.Equal(HttpStatusCode.OK, current.StatusCode);

        using var revoked = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            second.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            revoked.StatusCode);

        using var refresh = await RefreshAsync(
            client,
            second.RefreshToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            refresh.StatusCode);
    }

    [Fact]
    public async Task RevokeSession_OtherUsersSessionReturnsNotFound()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);
        await RegisterAsync(client, OtherEmail);

        var first = await LoginAsync(client);
        var other = await LoginAsync(client, OtherEmail);

        using var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/auth/sessions/{other.SessionId}",
            first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(
            "SessionNotFound",
            json.GetProperty("code").GetString());

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            other.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var refresh = await RefreshAsync(
            client,
            other.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task RevokeSession_UnknownSessionReturnsNotFound()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await SendAsync(
            client,
            HttpMethod.Delete,
            $"/api/auth/sessions/{Guid.NewGuid()}",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(
            "SessionNotFound",
            json.GetProperty("code").GetString());

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);
    }

    [Theory]
    [InlineData("GET", "/api/auth/sessions")]
    [InlineData("POST", "/api/auth/logout")]
    [InlineData("POST", "/api/auth/logout-all")]
    [InlineData("DELETE", "/api/auth/sessions/11111111-1111-1111-1111-111111111111")]
    public async Task SessionEndpoints_RequireAuthentication(
        string method,
        string path)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await SendAsync(
            client,
            new HttpMethod(method),
            path);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task GetSessions_RejectsInvalidAccessToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/sessions",
            "invalid-access-token");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task GetSessions_RejectsRevokedSessionJwt()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/sessions",
            login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task LogoutAll_AllowsNewLoginAfterRevocation()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var original = await LoginAsync(client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout-all",
            original.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        var newLogin = await LoginAsync(client);

        Assert.NotEqual(
            original.SessionId,
            newLogin.SessionId);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            newLogin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var oldSession = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            original.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldSession.StatusCode);
    }
}
