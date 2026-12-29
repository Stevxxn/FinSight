using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Api.Controllers;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FinSight.Infrastructure.Tests.Helpers;
using FinSight.Api.Middleware;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AdministrativeUserApiTests(
    PostgreSqlFixture fixture)
    : IntegrationTestBase(fixture)
{
    private const string Password =
        "FinSight!Administrative2027#";

    private const string Reason =
        "Administrative API integration test.";

    private const string BasePath = "/api/admin/users";

    private const string CookieName =
        "__Secure-FinSight.RefreshToken";

    private sealed record TestAccount(
        Guid Id,
        string Email,
        string AccessToken,
        string RefreshToken,
        Guid SessionId);

    private async Task<WebApplication> CreateApplicationAsync(
    TimeProvider? timeProvider = null)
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

        if (timeProvider is not null)
        {
            builder.Services.AddSingleton<TimeProvider>(
                timeProvider);
        }

        var app = builder.Build();

        await using (var scope = app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>()
                .InitializeAsync();
        }

        app.UseRouting();

        app.UseAuthentication();

        app.UseMiddleware<
            AdministrativeSecurityAuditMiddleware>();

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

    private static async Task<JsonElement> ReadJsonAsync(
        HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return document.RootElement.Clone();
    }

    private static async Task<TestAccount> CreateAccountAsync(
        WebApplication app,
        HttpClient client,
        bool administrator = false,
        bool emailConfirmed = true)
    {
        var email = $"{Guid.NewGuid():N}@example.test";

        Guid userId;

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                Email = email,
                UserName = email,
                EmailConfirmed = emailConfirmed,
                LockoutEnabled = true
            };

            Assert.True(
                (await manager.CreateAsync(
                    user, Password)).Succeeded);

            Assert.True(
                (await manager.AddToRoleAsync(
                    user, ApplicationRoles.User)).Succeeded);

            if (administrator)
            {
                Assert.True(
                    (await manager.AddToRoleAsync(
                        user, ApplicationRoles.Admin)).Succeeded);
            }

            userId = user.Id;
        }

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

        return new TestAccount(
            userId,
            email,
            json.GetProperty("accessToken").GetString()!,
            cookie.Split(';')[0][(CookieName.Length + 1)..],
            json.GetProperty("sessionId").GetGuid());
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? accessToken = null,
        object? body = null)
    {
        using var request = new HttpRequestMessage(
            method, path);

        if (accessToken is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", accessToken);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await client.SendAsync(request);
    }

    private static Task<HttpResponseMessage> LockAsync(
        HttpClient client,
        TestAccount actor,
        Guid targetId)
    {
        return SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{targetId}/lock",
            actor.AccessToken,
            new
            {
                reason = Reason,
                isIndefinite = true
            });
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

    [Theory]
    [InlineData("")]
    [InlineData("/detail")]
    [InlineData("/lock")]
    [InlineData("/unlock")]
    [InlineData("/revoke-sessions")]
    public async Task Endpoints_ShouldRejectAnonymousRequests(
        string operation)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var id = Guid.NewGuid();

        var path = operation switch
        {
            "" => BasePath,
            "/detail" => $"{BasePath}/{id}",
            _ => $"{BasePath}/{id}{operation}"
        };

        var method = operation is "" or "/detail"
            ? HttpMethod.Get
            : HttpMethod.Post;

        using var response = await SendAsync(
            client,
            method,
            path,
            body: method == HttpMethod.Post
                ? new { reason = Reason, isIndefinite = true }
                : null);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/detail")]
    [InlineData("/lock")]
    [InlineData("/unlock")]
    [InlineData("/revoke-sessions")]
    public async Task Endpoints_ShouldRejectRegularUsers(
        string operation)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var user = await CreateAccountAsync(app, client);

        var path = operation switch
        {
            "" => BasePath,
            "/detail" => $"{BasePath}/{user.Id}",
            _ => $"{BasePath}/{user.Id}{operation}"
        };

        var method = operation is "" or "/detail"
            ? HttpMethod.Get
            : HttpMethod.Post;

        using var response = await SendAsync(
            client,
            method,
            path,
            user.AccessToken,
            method == HttpMethod.Post
                ? new { reason = Reason, isIndefinite = true }
                : null);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task GetUsers_ShouldReturnPaginatedAccounts()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        await CreateAccountAsync(app, client);
        await CreateAccountAsync(app, client);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}?page=1&pageSize=2",
            admin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        Assert.Equal(1, json.GetProperty("page").GetInt32());
        Assert.Equal(2, json.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, json.GetProperty("totalCount").GetInt32());

        Assert.Equal(
            2, json.GetProperty("items").GetArrayLength());

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task GetUsers_ShouldSupportEmailSearch()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        var search = Uri.EscapeDataString(
            target.Email.ToUpperInvariant());

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}?search={search}",
            admin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        var user = Assert.Single(
            json.GetProperty("items").EnumerateArray().ToArray());

        Assert.Equal(
            target.Id, user.GetProperty("id").GetGuid());
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=2147483647&pageSize=100")]
    public async Task GetUsers_ShouldRejectInvalidPagination(
        string query)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}?{query}",
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Fact]
    public async Task GetUser_ShouldNotExposeSensitiveProperties()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}/{target.Id}",
            admin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        var expected = new[]
        {
            "administrativeLockUntilUtc",
            "automaticLockoutEnd",
            "createdAtUtc",
            "email",
            "emailConfirmed",
            "id",
            "isAdministrativelyLocked",
            "isAutomaticallyLocked",
            "isIndefinitelyLocked",
            "roles"
        };

        var actual = json.EnumerateObject()
            .Select(property => property.Name)
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(expected, actual);

        var body = await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(target.AccessToken, body);
        Assert.DoesNotContain(target.RefreshToken, body);

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task GetUser_ShouldReturnNotFound()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}/{Guid.NewGuid()}",
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Lock_ShouldInvalidateAccessAndRefreshTokens()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var locked = await LockAsync(
            client, admin, target.Id);

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);

        var json = await ReadJsonAsync(locked);

        Assert.Equal(
            1, json.GetProperty("revokedSessions").GetInt32());

        using var me = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            target.AccessToken);

        Assert.Equal(HttpStatusCode.Unauthorized, me.StatusCode);

        using var refresh = await RefreshAsync(
            client, target.RefreshToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            refresh.StatusCode);

        using var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = target.Email,
                password = Password
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            login.StatusCode);
    }

    [Fact]
    public async Task Lock_ShouldSupportTemporaryExpiration()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        var expiration = DateTimeOffset.UtcNow.AddHours(2);

        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/lock",
            admin.AccessToken,
            new
            {
                reason = Reason,
                isIndefinite = false,
                lockedUntilUtc = expiration
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}/{target.Id}",
            admin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        var json = await ReadJsonAsync(detail);

        Assert.True(
            json.GetProperty("isAdministrativelyLocked")
                .GetBoolean());

        Assert.False(
            json.GetProperty("isIndefinitelyLocked")
                .GetBoolean());

        Assert.InRange(
            json.GetProperty("administrativeLockUntilUtc")
                .GetDateTime(),
            expiration.UtcDateTime.AddMilliseconds(-1),
            expiration.UtcDateTime.AddMilliseconds(1));
    }

    [Fact]
    public async Task Lock_ShouldReturnConflictForDuplicateLock()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var first = await LockAsync(
            client, admin, target.Id);

        using var second = await LockAsync(
            client, admin, target.Id);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        Assert.Equal(
            HttpStatusCode.Conflict,
            second.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Invalid\nReason")]
    public async Task Lock_ShouldRejectInvalidReason(
        string? reason)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/lock",
            admin.AccessToken,
            new
            {
                reason,
                isIndefinite = true
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);
    }

    [Theory]
    [InlineData("lock")]
    [InlineData("unlock")]
    [InlineData("revoke-sessions")]
    public async Task Operations_ShouldProtectAdministrators(
        string operation)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var otherAdmin = await CreateAccountAsync(
            app, client, administrator: true);

        foreach (var target in new[] { admin, otherAdmin })
        {
            using var response = await SendAsync(
                client,
                HttpMethod.Post,
                $"{BasePath}/{target.Id}/{operation}",
                admin.AccessToken,
                new
                {
                    reason = Reason,
                    isIndefinite = true
                });

            Assert.Equal(
                HttpStatusCode.Forbidden,
                response.StatusCode);
        }

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeAuditEntries.ToListAsync());

        Assert.Empty(
            await context.AdministrativeLocks.ToListAsync());
    }

    [Fact]
    public async Task Unlock_ShouldAllowNewLoginOnly()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var locked = await LockAsync(
            client, admin, target.Id);

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);

        using var unlocked = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/unlock",
            admin.AccessToken,
            new { reason = Reason });

        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);

        using var oldSession = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            target.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldSession.StatusCode);

        using var oldRefresh = await RefreshAsync(
            client, target.RefreshToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldRefresh.StatusCode);

        using var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = target.Email,
                password = Password
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        var json = await ReadJsonAsync(login);

        Assert.NotEqual(
            target.SessionId,
            json.GetProperty("sessionId").GetGuid());
    }

    [Fact]
    public async Task Unlock_ShouldReturnConflictWhenNotLocked()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/unlock",
            admin.AccessToken,
            new { reason = Reason });

        Assert.Equal(
            HttpStatusCode.Conflict,
            response.StatusCode);
    }

    [Fact]
    public async Task RevokeSessions_ShouldPreserveOtherAccounts()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        var other = await CreateAccountAsync(app, client);

        using var revoked = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/revoke-sessions",
            admin.AccessToken,
            new { reason = Reason });

        Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);

        var json = await ReadJsonAsync(revoked);

        Assert.Equal(
            1, json.GetProperty("revokedSessions").GetInt32());

        using var targetMe = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            target.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            targetMe.StatusCode);

        using var otherMe = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            other.AccessToken);

        Assert.Equal(HttpStatusCode.OK, otherMe.StatusCode);

        using var refresh = await RefreshAsync(
            client, target.RefreshToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            refresh.StatusCode);

        using var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = target.Email,
                password = Password
            });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeLocks.ToListAsync());

        var audit =
            await context.AdministrativeAuditEntries.SingleAsync();

        Assert.Equal(admin.Id, audit.ActorUserId);
        Assert.Equal(target.Id, audit.TargetUserId);
        Assert.Equal(Reason, audit.Reason);

        Assert.Equal(
            AdministrativeAction.SessionsRevoked,
            audit.Action);
    }

    [Fact]
    public async Task Endpoints_ShouldRejectRevokedAdminSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var logout = await SendAsync(
            client,
            HttpMethod.Post,
            "/api/auth/logout",
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        using var list = await SendAsync(
            client,
            HttpMethod.Get,
            BasePath,
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            list.StatusCode);

        using var locked = await LockAsync(
            client, admin, target.Id);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            locked.StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/detail")]
    [InlineData("/lock")]
    [InlineData("/unlock")]
    [InlineData("/revoke-sessions")]
    public async Task Endpoints_ShouldRejectUnverifiedAdministrator(
        string operation)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app,
            client,
            administrator: true,
            emailConfirmed: false);

        var target = await CreateAccountAsync(app, client);

        var path = operation switch
        {
            "" => BasePath,
            "/detail" => $"{BasePath}/{target.Id}",
            _ => $"{BasePath}/{target.Id}{operation}"
        };

        var method = operation is "" or "/detail"
            ? HttpMethod.Get
            : HttpMethod.Post;

        using var response = await SendAsync(
            client,
            method,
            path,
            admin.AccessToken,
            method == HttpMethod.Post
                ? new { reason = Reason, isIndefinite = true }
                : null);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeAuditEntries.ToListAsync());

        Assert.Empty(
            await context.AdministrativeLocks.ToListAsync());
    }

    [Fact]
    public async Task Lock_ShouldReturnNotFoundForUnknownAccount()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        using var response = await LockAsync(
            client, admin, Guid.NewGuid());

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);
    }

    [Fact]
    public async Task Endpoints_ShouldCheckCurrentEmailConfirmation()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app,
            client,
            administrator: true);

        using var initial = await SendAsync(
            client,
            HttpMethod.Get,
            BasePath,
            admin.AccessToken);

        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);

        await using (var context = CreateDbContext())
        {
            var user = await context.Users.SingleAsync(
                user => user.Id == admin.Id);

            user.EmailConfirmed = false;

            await context.SaveChangesAsync();
        }

        using var rejected = await SendAsync(
            client,
            HttpMethod.Get,
            BasePath,
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            rejected.StatusCode);

        await using (var context = CreateDbContext())
        {
            var user = await context.Users.SingleAsync(
                user => user.Id == admin.Id);

            user.EmailConfirmed = true;

            await context.SaveChangesAsync();
        }

        using var restored = await SendAsync(
            client,
            HttpMethod.Get,
            BasePath,
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.OK,
            restored.StatusCode);
    }

    [Fact]
    public async Task TemporaryLock_ShouldExpireWithoutRestoringOldSessions()
    {
        var clock = new ManualTimeProvider(
            DateTimeOffset.UtcNow);

        await using var app =
            await CreateApplicationAsync(clock);

        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app,
            client,
            administrator: true);

        var target = await CreateAccountAsync(app, client);

        var expiration = clock.GetUtcNow().AddMinutes(2);

        using var locked = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/lock",
            admin.AccessToken,
            new
            {
                reason = Reason,
                isIndefinite = false,
                lockedUntilUtc = expiration
            });

        Assert.Equal(
            HttpStatusCode.OK,
            locked.StatusCode);

        using var blockedLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = target.Email,
                password = Password
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            blockedLogin.StatusCode);

        // Advance beyond the administrative lock expiration.
        clock.Advance(TimeSpan.FromMinutes(3));

        using var detail = await SendAsync(
            client,
            HttpMethod.Get,
            $"{BasePath}/{target.Id}",
            admin.AccessToken);

        Assert.Equal(
            HttpStatusCode.OK,
            detail.StatusCode);

        var user = await ReadJsonAsync(detail);

        Assert.False(
            user.GetProperty("isAdministrativelyLocked")
                .GetBoolean());

        Assert.False(
            user.GetProperty("isIndefinitelyLocked")
                .GetBoolean());

        Assert.Equal(
            JsonValueKind.Null,
            user.GetProperty("administrativeLockUntilUtc")
                .ValueKind);

        using var oldAccess = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            target.AccessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldAccess.StatusCode);

        using var oldRefresh = await RefreshAsync(
            client,
            target.RefreshToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            oldRefresh.StatusCode);

        using var newLogin = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = target.Email,
                password = Password
            });

        Assert.Equal(
            HttpStatusCode.OK,
            newLogin.StatusCode);

        var login = await ReadJsonAsync(newLogin);

        Assert.NotEqual(
            target.SessionId,
            login.GetProperty("sessionId").GetGuid());

        await using var context = CreateDbContext();

        var previousSession =
            await context.AuthenticationSessions.SingleAsync(
                session => session.Id == target.SessionId);

        Assert.True(previousSession.IsRevoked());

        var audit = await context.AdministrativeAuditEntries
            .SingleAsync();

        Assert.Equal(
            AdministrativeAction.AccountTemporarilyLocked,
            audit.Action);
    }

    private async Task<List<AdministrativeSecurityEvent>>
        WaitForSecurityEventsAsync(int expectedCount)
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));

        while (true)
        {
            await using var context = CreateDbContext();

            var events = await context
                .AdministrativeSecurityEvents
                .AsNoTracking()
                .OrderBy(x => x.OccurredAtUtc)
                .ToListAsync(timeout.Token);

            if (events.Count >= expectedCount)
            {
                return events;
            }

            await Task.Delay(
                TimeSpan.FromMilliseconds(50),
                timeout.Token);
        }
    }

    [Fact]
    public async Task Audit_ShouldRecordAnonymousRequest()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            BasePath);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Null(securityEvent.ActorUserId);
        Assert.Null(securityEvent.RequestedTargetUserId);
        Assert.Equal("ListUsers", securityEvent.Operation);
        Assert.Equal(401, securityEvent.StatusCode);

        Assert.Equal(
            DateTimeKind.Utc,
            securityEvent.OccurredAtUtc.Kind);
    }

    [Fact]
    public async Task Audit_ShouldRecordForbiddenRegularUser()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var user = await CreateAccountAsync(app, client);
        var targetId = Guid.NewGuid();

        using var response = await LockAsync(
            client, user, targetId);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Equal(user.Id, securityEvent.ActorUserId);

        Assert.Equal(
            targetId,
            securityEvent.RequestedTargetUserId);

        Assert.Equal("LockUser", securityEvent.Operation);
        Assert.Equal(403, securityEvent.StatusCode);
    }

    [Theory]
    [InlineData("lock", "LockUser")]
    [InlineData("unlock", "UnlockUser")]
    [InlineData("revoke-sessions", "RevokeSessions")]
    public async Task Audit_ShouldRecordProtectedAccountAttempt(
        string route,
        string operation)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(
            app, client, administrator: true);

        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/{route}",
            admin.AccessToken,
            new
            {
                reason = Reason,
                isIndefinite = true
            });

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Equal(admin.Id, securityEvent.ActorUserId);

        Assert.Equal(
            target.Id,
            securityEvent.RequestedTargetUserId);

        Assert.Equal(operation, securityEvent.Operation);
        Assert.Equal(403, securityEvent.StatusCode);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.AdministrativeAuditEntries.ToListAsync());

        Assert.Empty(
            await context.AdministrativeLocks.ToListAsync());
    }

    [Fact]
    public async Task Audit_ShouldRecordUnknownTarget()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var targetId = Guid.NewGuid();

        using var response = await LockAsync(
            client, admin, targetId);

        Assert.Equal(
            HttpStatusCode.NotFound,
            response.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Equal(admin.Id, securityEvent.ActorUserId);

        Assert.Equal(
            targetId,
            securityEvent.RequestedTargetUserId);

        Assert.Equal("LockUser", securityEvent.Operation);
        Assert.Equal(404, securityEvent.StatusCode);

        await using var context = CreateDbContext();

        Assert.False(
            await context.Users.AnyAsync(
                user => user.Id == targetId));
    }

    [Fact]
    public async Task Audit_ShouldRecordInvalidRequest()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var response = await SendAsync(
            client,
            HttpMethod.Post,
            $"{BasePath}/{target.Id}/lock",
            admin.AccessToken,
            new
            {
                reason = "",
                isIndefinite = true
            });

        Assert.Equal(
            HttpStatusCode.BadRequest,
            response.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Equal(admin.Id, securityEvent.ActorUserId);

        Assert.Equal(
            target.Id,
            securityEvent.RequestedTargetUserId);

        Assert.Equal("LockUser", securityEvent.Operation);
        Assert.Equal(400, securityEvent.StatusCode);
    }

    [Fact]
    public async Task Audit_ShouldRecordConflictWithoutDuplicatingSuccess()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var admin = await CreateAccountAsync(
            app, client, administrator: true);

        var target = await CreateAccountAsync(app, client);

        using var first = await LockAsync(
            client, admin, target.Id);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using var second = await LockAsync(
            client, admin, target.Id);

        Assert.Equal(
            HttpStatusCode.Conflict,
            second.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Equal(admin.Id, securityEvent.ActorUserId);

        Assert.Equal(
            target.Id,
            securityEvent.RequestedTargetUserId);

        Assert.Equal("LockUser", securityEvent.Operation);
        Assert.Equal(409, securityEvent.StatusCode);

        await using var context = CreateDbContext();

        var successfulAudit = await context
            .AdministrativeAuditEntries
            .SingleAsync();

        Assert.Equal(
            AdministrativeAction.AccountIndefinitelyLocked,
            successfulAudit.Action);

        Assert.Equal(
            1,
            await context.AdministrativeLocks.CountAsync());
    }

    [Fact]
    public async Task Audit_ShouldNotTrustInvalidToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await SendAsync(
            client,
            HttpMethod.Get,
            BasePath,
            "invalid.jwt.token");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        var securityEvent = Assert.Single(
            await WaitForSecurityEventsAsync(1));

        Assert.Null(securityEvent.ActorUserId);
        Assert.Null(securityEvent.RequestedTargetUserId);
        Assert.Equal("ListUsers", securityEvent.Operation);
        Assert.Equal(401, securityEvent.StatusCode);
    }
}
