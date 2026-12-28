
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Api.Controllers;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthenticationEndpointTests
    : IntegrationTestBase
{
    private const string Email = "finsight-user@example.test";
    private const string Password = "Mi perro viaja por Marte";

    private const string CookieName =
        "__Secure-FinSight.RefreshToken";

    public AuthenticationEndpointTests(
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
                        RandomNumberGenerator.GetBytes(32))
            });

        builder.WebHost.UseTestServer();

        builder.Services
            .AddControllers()
            .AddApplicationPart(
                typeof(AuthController).Assembly);

        builder.Services.AddInfrastructure(
            builder.Configuration);

        builder.Services.AddFinSightJwtAuthentication(
            builder.Configuration);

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

        client.BaseAddress =
            new Uri("https://localhost");

        return client;
    }

    private static Task<HttpResponseMessage> RegisterAsync(
        HttpClient client,
        string email = Email,
        string password = Password)
    {
        return client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password });
    }

    private static Task<HttpResponseMessage> LoginAsync(
        HttpClient client,
        string email = Email,
        string password = Password)
    {
        return client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password });
    }

    private static async Task<JsonElement> ReadJsonAsync(
        HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return document.RootElement.Clone();
    }

    private static async Task RegisterUserAsync(
        HttpClient client)
    {
        using var response = await RegisterAsync(client);

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);
    }

    private static string GetRefreshToken(
        HttpResponseMessage response)
    {
        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                CookieName + "=",
                StringComparison.Ordinal));

        return cookie.Split(';')[0]
            [(CookieName.Length + 1)..];
    }

    [Fact]
    public async Task Register_ValidRequest_ReturnsCreated()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await RegisterAsync(client);

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.NotEqual(
            Guid.Empty,
            json.GetProperty("id").GetGuid());

        Assert.Equal(
            Email,
            json.GetProperty("email").GetString());

        Assert.False(
            json.GetProperty("emailConfirmed").GetBoolean());

        var roles = json.GetProperty("roles")
            .EnumerateArray()
            .Select(role => role.GetString())
            .ToArray();

        Assert.Equal("User", Assert.Single(roles));
    }

    [Fact]
    public async Task Register_PersistsHashedPassword()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.NotNull(user.PasswordHash);
        Assert.NotEqual(Password, user.PasswordHash);
        Assert.True(user.LockoutEnabled);
        Assert.False(user.EmailConfirmed);

        await using var scope =
            app.Services.CreateAsyncScope();

        var manager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var storedUser =
            await manager.FindByEmailAsync(Email);

        Assert.NotNull(storedUser);

        Assert.True(
            await manager.CheckPasswordAsync(
                storedUser,
                Password));
    }

    [Fact]
    public async Task Register_DoesNotCreateSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await RegisterAsync(client);

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        Assert.False(
            response.Headers.Contains("Set-Cookie"));

        await using var context = CreateDbContext();

        Assert.Empty(await context.AuthenticationSessions
            .ToListAsync());

        Assert.Empty(await context.RefreshTokens
            .ToListAsync());
    }

    [Theory]
    [InlineData("finsight-user@example.test")]
    [InlineData("FINSIGHT-USER@EXAMPLE.TEST")]
    public async Task Register_DuplicateEmail_ReturnsConflict(
        string duplicateEmail)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var response = await RegisterAsync(
            client,
            duplicateEmail);

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());
        Assert.Equal(1, await context.UserRoles.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid-email")]
    public async Task Register_InvalidEmail_ReturnsBadRequest(
        string email)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await RegisterAsync(
            client,
            email);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        await using var context = CreateDbContext();

        Assert.Equal(0, await context.Users.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    [InlineData("passwordpassword")]
    [InlineData("aaaaaaaaaaaaaaaaaaaa")]
    public async Task Register_InvalidPassword_ReturnsBadRequest(
        string password)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await RegisterAsync(
            client,
            password: password);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        await using var context = CreateDbContext();

        Assert.Equal(0, await context.Users.CountAsync());
    }

    [Fact]
    public async Task Register_ExcessivePasswordLength_IsRejected()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await RegisterAsync(
            client,
            password: new string('a', 129));

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task Register_CannotAssignAdministratorRole()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = Email,
                password = Password,
                role = "Admin",
                roles = new[] { "Admin" }
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        var roles = json.GetProperty("roles")
            .EnumerateArray()
            .Select(role => role.GetString())
            .ToArray();

        Assert.Equal("User", Assert.Single(roles));
    }

    [Fact]
    public async Task Login_ValidCredentials_ReturnsAccessToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var response = await LoginAsync(client);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.False(string.IsNullOrWhiteSpace(
            json.GetProperty("accessToken").GetString()));

        Assert.Equal(
            "Bearer",
            json.GetProperty("tokenType").GetString());

        Assert.NotEqual(
            Guid.Empty,
            json.GetProperty("sessionId").GetGuid());

        Assert.True(
            json.GetProperty("expiresAtUtc").GetDateTime()
                > DateTime.UtcNow);
    }

    [Fact]
    public async Task Login_PersistsSessionAndRefreshTokenHash()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var response = await LoginAsync(client);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        var rawToken = GetRefreshToken(response);

        await using var context = CreateDbContext();

        var session =
            await context.AuthenticationSessions.SingleAsync();

        var token =
            await context.RefreshTokens.SingleAsync();

        var user = await context.Users.SingleAsync();

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        Assert.Equal(user.Id, session.UserId);

        Assert.Equal(
            json.GetProperty("sessionId").GetGuid(),
            session.Id);

        Assert.Equal(session.Id, token.SessionId);

        Assert.Equal(
            generator.Hash(rawToken),
            token.TokenHash);

        Assert.NotEqual(rawToken, token.TokenHash);

        Assert.Equal(
            TimeSpan.FromDays(30),
            session.ExpiresAtUtc - session.CreatedAtUtc);

        Assert.Equal(
            TimeSpan.FromDays(7),
            token.ExpiresAtUtc - token.CreatedAtUtc);

        Assert.Null(session.RevokedAtUtc);
        Assert.Null(token.RevokedAtUtc);
        Assert.Null(token.ConsumedAtUtc);
    }

    [Fact]
    public async Task Login_RefreshCookie_HasSecurityAttributes()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var response = await LoginAsync(client);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var cookie = Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                CookieName + "=",
                StringComparison.Ordinal));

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
    public async Task Login_DoesNotExposeRefreshTokenInJson()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var response = await LoginAsync(client);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var rawToken = GetRefreshToken(response);

        var body = await response.Content.ReadAsStringAsync();

        var json = await ReadJsonAsync(response);

        Assert.False(
            json.TryGetProperty("refreshToken", out _));

        Assert.False(
            json.TryGetProperty("passwordHash", out _));

        Assert.DoesNotContain(rawToken, body);
    }

    [Fact]
    public async Task Login_InvalidPassword_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var response = await LoginAsync(
            client,
            password: "incorrect-password");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        Assert.False(
            response.Headers.Contains("Set-Cookie"));

        await using var context = CreateDbContext();

        Assert.Equal(
            0,
            await context.AuthenticationSessions.CountAsync());

        Assert.Equal(
            0,
            await context.RefreshTokens.CountAsync());
    }

    [Fact]
    public async Task Login_UnknownUser_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await LoginAsync(
            client,
            email: "unknown@example.test");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(
            "InvalidCredentials",
            json.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Login_UnknownUserAndWrongPassword_SameError()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var wrongPassword = await LoginAsync(
            client,
            password: "incorrect-password");

        using var unknownUser = await LoginAsync(
            client,
            email: "unknown@example.test");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            wrongPassword.StatusCode);

        Assert.Equal(
            wrongPassword.StatusCode,
            unknownUser.StatusCode);

        Assert.Equal(
            await wrongPassword.Content.ReadAsStringAsync(),
            await unknownUser.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_FiveFailures_LocksAccount()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var failure = await LoginAsync(
                client,
                password: "incorrect-password");

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                failure.StatusCode);
        }

        using var response = await LoginAsync(client);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.NotNull(user.LockoutEnd);

        Assert.True(
            user.LockoutEnd.Value > DateTimeOffset.UtcNow);

        Assert.Equal(
            0,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task Login_MultipleDevices_CreateIndependentSessions()
    {
        await using var app = await CreateApplicationAsync();

        using var firstClient = CreateClient(app);
        using var secondClient = CreateClient(app);

        await RegisterUserAsync(firstClient);

        firstClient.DefaultRequestHeaders.UserAgent
            .ParseAdd("FinSightDesktop/1.0");

        secondClient.DefaultRequestHeaders.UserAgent
            .ParseAdd("FinSightMobile/1.0");

        using var first = await LoginAsync(firstClient);
        using var second = await LoginAsync(secondClient);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        var firstJson = await ReadJsonAsync(first);
        var secondJson = await ReadJsonAsync(second);

        Assert.NotEqual(
            firstJson.GetProperty("sessionId").GetGuid(),
            secondJson.GetProperty("sessionId").GetGuid());

        Assert.NotEqual(
            GetRefreshToken(first),
            GetRefreshToken(second));

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.Contains(
            sessions,
            session => session.UserAgent == "FinSightDesktop/1.0");

        Assert.Contains(
            sessions,
            session => session.UserAgent == "FinSightMobile/1.0");

        Assert.Equal(
            2,
            await context.RefreshTokens.CountAsync());
    }

    [Fact]
    public async Task Me_WithoutAccessToken_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response =
            await client.GetAsync("/api/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task Me_WithValidAccessToken_ReturnsProfile()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterUserAsync(client);

        using var login = await LoginAsync(client);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var loginJson = await ReadJsonAsync(login);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                loginJson.GetProperty("accessToken").GetString());

        using var response =
            await client.GetAsync("/api/auth/me");

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        var profile = await ReadJsonAsync(response);

        Assert.Equal(
            Email,
            profile.GetProperty("email").GetString());

        Assert.Equal(
            loginJson.GetProperty("user")
                .GetProperty("id").GetGuid(),
            profile.GetProperty("id").GetGuid());

        Assert.False(
            profile.TryGetProperty("passwordHash", out _));

        Assert.False(
            profile.TryGetProperty("securityStamp", out _));
    }

    [Fact]
    public async Task Me_WithInvalidAccessToken_ReturnsUnauthorized()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                "invalid-token");

        using var response =
            await client.GetAsync("/api/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
