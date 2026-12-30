using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection.Extensions;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Google;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Api.Controllers;
using FinSight.Api.Middleware;
using FinSight.Api.Security;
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
public sealed class PasswordChangeApiTests : IntegrationTestBase
{
    private const string Email =
        "session-security@example.test";

    private const string OtherEmail =
        "other-session@example.test";

    private const string Password =
        "Mi perro viaja por Marte";

    private const string NewPassword =
        "Mi gato explora Saturno 2027";

    private const string CookieName =
        "__Secure-FinSight.RefreshToken";

    public PasswordChangeApiTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<WebApplication> CreateApplicationAsync(int passwordLimit = 20)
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
                    "123456789-finsight-test.apps.googleusercontent.com",

                ["RateLimiting:ChangePassword"] =
                    passwordLimit.ToString(
                        System.Globalization.CultureInfo.InvariantCulture),

                ["BrowserSecurity:AllowedOrigins:0"] =
                    "https://localhost"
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

        builder.Services.AddFinSightCors(
            builder.Configuration);

        builder.Services.AddFinSightRateLimiting(
            builder.Configuration);

        builder.Services.RemoveAll<IGoogleTokenValidator>();

        builder.Services.AddSingleton<FakeGoogleTokenValidator>();

        builder.Services.AddSingleton<IGoogleTokenValidator>(
            services => services
                .GetRequiredService<FakeGoogleTokenValidator>());

        var app = builder.Build();

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>();

            await initializer.InitializeAsync();
        }

        app.UseMiddleware<SecurityHeadersMiddleware>();
        app.UseMiddleware<GlobalExceptionMiddleware>();

        app.UseRouting();

        app.UseMiddleware<
            PreAuthenticationRateLimitMiddleware>();

        app.UseCors(FinSightCors.PolicyName);

        app.UseMiddleware<
            BrowserRequestSecurityMiddleware>();

        app.UseAuthentication();

        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapControllers();

        await app.StartAsync();

        return app;
    }

    private static HttpClient CreateClient(WebApplication app)
    {
        var client = app.GetTestClient();

        client.BaseAddress = new Uri("https://localhost");

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "X-FinSight-Request", "browser");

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


    private static async Task<HttpResponseMessage> ChangeAsync(
        HttpClient client,
        string? accessToken,
        string currentPassword = Password,
        string newPassword = NewPassword)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/change-password");

        request.Content = JsonContent.Create(new
        {
            currentPassword,
            newPassword
        });

        if (accessToken is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task ChangePassword_RevokesAllOwnedSessions()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        using var changed = await ChangeAsync(
            client, first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            changed.StatusCode);

        AssertRefreshCookieDeleted(changed);

        foreach (var login in new[] { first, second })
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
                client, login.RefreshToken);

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                refresh.StatusCode);
        }

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.All(sessions, session =>
        {
            Assert.NotNull(session.RevokedAtUtc);

            Assert.Equal(
                SessionRevocationReason.PasswordChanged,
                session.RevocationReason);
        });

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(2, tokens.Count);

        Assert.All(tokens,
            token => Assert.NotNull(token.RevokedAtUtc));
    }

    [Fact]
    public async Task ChangePassword_OnlyNewPasswordCanAuthenticate()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var changed = await ChangeAsync(
            client, login.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            changed.StatusCode);

        using var oldLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = Email, password = Password });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldLogin.StatusCode);

        using var newLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email = Email, password = NewPassword });

        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RequiresAuthentication()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await ChangeAsync(client, null);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RejectsRevokedSession()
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

        using var response = await ChangeAsync(
            client, login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RejectsIncorrectCurrentPassword()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await ChangeAsync(
            client,
            login.AccessToken,
            "Incorrect current password");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(
            "InvalidCurrentPassword",
            json.GetProperty("code").GetString());

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.Equal(1, user.AccessFailedCount);

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa")]
    [InlineData(Password)]
    public async Task ChangePassword_RejectsInvalidNewPassword(
        string newPassword)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await ChangeAsync(
            client,
            login.AccessToken,
            Password,
            newPassword);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        await LoginAsync(client);
    }

    [Fact]
    public async Task ChangePassword_RejectsOversizedPassword()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var response = await ChangeAsync(
            client,
            login.AccessToken,
            Password,
            new string('X', 129));

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_PreservesOtherUsersSessions()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);
        await RegisterAsync(client, OtherEmail);

        var first = await LoginAsync(client);
        var other = await LoginAsync(client, OtherEmail);

        using var changed = await ChangeAsync(
            client, first.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            changed.StatusCode);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            other.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using var refresh = await RefreshAsync(
            client, other.RefreshToken);

        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RepeatedFailuresLockAccount()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        for (var i = 0; i < 5; i++)
        {
            using var response = await ChangeAsync(
                client,
                first.AccessToken,
                "Incorrect current password");

            Assert.Equal(
                i < 4
                    ? HttpStatusCode.BadRequest
                    : HttpStatusCode.Unauthorized,
                response.StatusCode);
        }

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.NotNull(user.LockoutEnd);

        Assert.True(
            user.LockoutEnd > DateTimeOffset.UtcNow);

        var sessions = await context.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.All(sessions, session =>
        {
            Assert.NotNull(session.RevokedAtUtc);

            Assert.Equal(
                SessionRevocationReason.AccountLocked,
                session.RevocationReason);
        });

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            second.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_ConcurrentRequestsOnlyOneSucceeds()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        var responses = await Task.WhenAll(
            ChangeAsync(client, first.AccessToken),
            ChangeAsync(client, second.AccessToken));

        try
        {
            Assert.Single(responses,
                response => response.StatusCode
                    == HttpStatusCode.NoContent);

            Assert.Single(responses,
                response => response.StatusCode
                    == HttpStatusCode.Unauthorized);
        }
        finally
        {
            foreach (var response in responses)
            {
                response.Dispose();
            }
        }

        await using var context = CreateDbContext();

        Assert.Equal(
            2,
            await context.AuthenticationSessions
                .CountAsync(session =>
                    session.RevokedAtUtc != null));
    }

    [Fact]
    public async Task ChangePassword_RateLimitIsSharedAcrossSessions()
    {
        await using var app = await CreateApplicationAsync(
            passwordLimit: 2);

        using var client = CreateClient(app);

        await RegisterAsync(client);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client);

        foreach (var login in new[] { first, second })
        {
            using var response = await ChangeAsync(
                client,
                login.AccessToken,
                "Incorrect current password");

            Assert.Equal(
                HttpStatusCode.BadRequest,
                response.StatusCode);
        }

        using var rejected = await ChangeAsync(
            client, second.AccessToken);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            rejected.StatusCode);

        Assert.True(rejected.Headers.CacheControl?.NoStore);

        Assert.True(
            rejected.Headers.Contains("Retry-After"));

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.Equal(2, user.AccessFailedCount);
    }

    [Fact]
    public async Task ChangePassword_RejectsMissingCsrfHeader()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        client.DefaultRequestHeaders.Remove(
            "X-FinSight-Request");

        using var response = await ChangeAsync(
            client, login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);
    }

    [Fact]
    public async Task ChangePassword_RollsBackWhenRevocationFails()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        await using var context = CreateDbContext();

        var originalHash = await context.Users
            .Select(user => user.PasswordHash)
            .SingleAsync();

        var databaseName = context.Database
            .GetDbConnection().Database;

        Assert.Equal("finsight_test", databaseName);

        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE refresh_tokens
            ADD CONSTRAINT ck_test_password_change_failure
            CHECK (revoked_at_utc IS NULL)
            """);

        try
        {
            using var response = await ChangeAsync(
                client, login.AccessToken);

            Assert.Equal(
                HttpStatusCode.InternalServerError,
                response.StatusCode);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE refresh_tokens
                DROP CONSTRAINT IF EXISTS
                    ck_test_password_change_failure
                """);
        }

        await using var verification = CreateDbContext();

        var persistedHash = await verification.Users
            .Select(user => user.PasswordHash)
            .SingleAsync();

        Assert.Equal(originalHash, persistedHash);

        var session = await verification.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);

        var token = await verification.RefreshTokens
            .SingleAsync();

        Assert.Null(token.RevokedAtUtc);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        await LoginAsync(client);
    }

    [Fact]
    public async Task ChangePassword_GoogleAccountWithoutPassword()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var challenge = await client.PostAsync(
            "/api/auth/google/challenge",
            null);

        Assert.Equal(
            HttpStatusCode.OK,
            challenge.StatusCode);

        var challengeJson = await ReadJsonAsync(challenge);

        var nonce = challengeJson
            .GetProperty("nonce").GetString()!;

        const string challengeCookie =
            "__Secure-FinSight.GoogleChallenge";

        var cookie = Assert.Single(
            challenge.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                challengeCookie + "=",
                StringComparison.Ordinal));

        var binding = cookie.Split(';')[0]
            [(challengeCookie.Length + 1)..];

        var validator = app.Services
            .GetRequiredService<FakeGoogleTokenValidator>();

        var token = validator.RegisterIdentity(
            new GoogleIdentity(
                "password-change-google-subject",
                "google-password-test@example.test",
                true,
                nonce));

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/google");

        request.Content = JsonContent.Create(
            new { idToken = token });

        request.Headers.TryAddWithoutValidation(
            "Cookie",
            $"{challengeCookie}={binding}");

        using var login = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var loginJson = await ReadJsonAsync(login);

        var accessToken = loginJson
            .GetProperty("accessToken").GetString()!;

        using var changed = await ChangeAsync(
            client, accessToken);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            changed.StatusCode);

        var json = await ReadJsonAsync(changed);

        Assert.Equal(
            "PasswordUnavailable",
            json.GetProperty("code").GetString());

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.Null(user.PasswordHash);

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);
    }

    [Fact]
    public async Task ChangePassword_RejectsAdministrativelyLockedAccount()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);
        await RegisterAsync(client, OtherEmail);

        var login = await LoginAsync(client);

        await using var context = CreateDbContext();

        var user = await context.Users
            .SingleAsync(value => value.Email == Email);

        var actor = await context.Users
            .SingleAsync(value => value.Email == OtherEmail);

        var originalHash = user.PasswordHash;

        context.AdministrativeLocks.Add(
            new AdministrativeLock(
                user.Id,
                actor.Id,
                DateTime.UtcNow,
                null,
                "Password change integration test"));

        await context.SaveChangesAsync();

        using var changed = await ChangeAsync(
            client, login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            changed.StatusCode);

        await context.Entry(user).ReloadAsync();

        Assert.Equal(originalHash, user.PasswordHash);
    }

    [Fact]
    public async Task ChangePassword_RejectsBlockedPassword()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var changed = await ChangeAsync(
            client,
            login.AccessToken,
            Password,
            "passwordpassword");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            changed.StatusCode);

        var json = await ReadJsonAsync(changed);

        Assert.Equal(
            "PasswordRejected",
            json.GetProperty("code").GetString());

        await LoginAsync(client);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            login.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RejectsOversizedCurrentPassword()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        using var changed = await ChangeAsync(
            client,
            login.AccessToken,
            new string('X', 129));

        Assert.Equal(
            HttpStatusCode.BadRequest,
            changed.StatusCode);

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.Equal(0, user.AccessFailedCount);

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);
    }

    [Fact]
    public async Task ChangePassword_RateLimitIsIndependentPerUser()
    {
        await using var app = await CreateApplicationAsync(
            passwordLimit: 1);

        using var client = CreateClient(app);

        await RegisterAsync(client);
        await RegisterAsync(client, OtherEmail);

        var first = await LoginAsync(client);
        var second = await LoginAsync(client, OtherEmail);

        using var failed = await ChangeAsync(
            client,
            first.AccessToken,
            "Incorrect current password");

        Assert.Equal(
            HttpStatusCode.BadRequest,
            failed.StatusCode);

        using var limited = await ChangeAsync(
            client, first.AccessToken);

        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            limited.StatusCode);

        using var changed = await ChangeAsync(
            client, second.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            changed.StatusCode);

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            first.AccessToken);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RejectsUntrustedOrigin()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        var login = await LoginAsync(client);

        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "Origin",
            "https://untrusted.example.test");

        using var changed = await ChangeAsync(
            client, login.AccessToken);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            changed.StatusCode);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.Null(session.RevokedAtUtc);

        var user = await context.Users.SingleAsync();

        Assert.Equal(0, user.AccessFailedCount);
    }
}
