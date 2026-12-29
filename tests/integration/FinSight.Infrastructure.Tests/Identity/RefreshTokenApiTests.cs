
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
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using FinSight.Application.Authentication.Contracts;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Persistence;
using Npgsql;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class RefreshTokenApiTests : IntegrationTestBase
{
    private const string Email =
        "refresh-security@example.test";

    private const string Password =
        "Mi perro viaja por Marte";

    private const string CookieName =
        "__Secure-FinSight.RefreshToken";

    public RefreshTokenApiTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<WebApplication> CreateApplicationAsync(
    TimeProvider? clock = null)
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
            .AddApplicationPart(typeof(AuthController).Assembly);

        builder.Services.AddInfrastructure(
            builder.Configuration);

        if (clock is not null)
        {
            builder.Services.AddSingleton<TimeProvider>(clock);
        }

        builder.Services.AddFinSightJwtAuthentication(
            builder.Configuration);

        builder.Services.AddFinSightGoogleAuthentication(
            builder.Configuration);

        builder.Logging.ClearProviders();
        builder.Logging.AddConsole();
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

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

    private static async Task RegisterAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = Email,
                password = Password
            });

        Assert.Equal(
            HttpStatusCode.Created,
            response.StatusCode);
    }

    private static async Task<HttpResponseMessage> LoginAsync(
        HttpClient client)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = Email,
                password = Password
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return response;
    }

    private static async Task<JsonElement> ReadJsonAsync(
        HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        return document.RootElement.Clone();
    }

    private static string GetCookieHeader(
        HttpResponseMessage response)
    {
        return Assert.Single(
            response.Headers.GetValues("Set-Cookie"),
            value => value.StartsWith(
                CookieName + "=",
                StringComparison.Ordinal));
    }

    private static string GetRefreshToken(
        HttpResponseMessage response)
    {
        return GetCookieHeader(response)
            .Split(';')[0][(CookieName.Length + 1)..];
    }

    private static async Task<HttpResponseMessage> RefreshAsync(
        HttpClient client,
        string? token,
        string? requestHeader = "refresh")
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/refresh");

        if (token is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "Cookie",
                $"{CookieName}={token}");
        }

        if (requestHeader is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "X-FinSight-Request",
                requestHeader);
        }

        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> GetMeAsync(
        HttpClient client,
        string accessToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            "/api/auth/me");

        request.Headers.Authorization =
            new AuthenticationHeaderValue(
                "Bearer",
                accessToken);

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Refresh_ValidToken_ReturnsNewAccessToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = await ReadJsonAsync(login);

        using var response = await RefreshAsync(
            client,
            GetRefreshToken(login));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var refreshed = await ReadJsonAsync(response);

        Assert.NotEqual(
            original.GetProperty("accessToken").GetString(),
            refreshed.GetProperty("accessToken").GetString());

        Assert.Equal(
            "Bearer",
            refreshed.GetProperty("tokenType").GetString());
    }

    [Fact]
    public async Task Refresh_PreservesSessionId()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        using var response = await RefreshAsync(
            client,
            GetRefreshToken(login));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var original = await ReadJsonAsync(login);
        var refreshed = await ReadJsonAsync(response);

        Assert.Equal(
            original.GetProperty("sessionId").GetGuid(),
            refreshed.GetProperty("sessionId").GetGuid());

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task Refresh_RotatesRefreshToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        using var response = await RefreshAsync(
            client,
            original);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.NotEqual(
            original,
            GetRefreshToken(response));
    }

    [Fact]
    public async Task Refresh_PersistsReplacementAndConsumesOriginal()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        using var response = await RefreshAsync(
            client,
            original);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var replacement = GetRefreshToken(response);

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        await using var context = CreateDbContext();

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(2, tokens.Count);

        var consumed = Assert.Single(
            tokens,
            token => token.TokenHash == generator.Hash(original));

        var active = Assert.Single(
            tokens,
            token => token.TokenHash == generator.Hash(replacement));

        Assert.NotNull(consumed.ConsumedAtUtc);

        Assert.Equal(
            active.Id,
            consumed.ReplacedByTokenId);

        Assert.Equal(
            consumed.SessionId,
            active.SessionId);

        Assert.Null(active.ConsumedAtUtc);
        Assert.Null(active.RevokedAtUtc);

        Assert.DoesNotContain(
            tokens,
            token => token.TokenHash == original
                || token.TokenHash == replacement);
    }

    [Fact]
    public async Task Refresh_CookiePreservesSecurityAttributes()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        using var response = await RefreshAsync(
            client,
            GetRefreshToken(login));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var attributes = GetCookieHeader(response)
            .Split(';')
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
    public async Task Refresh_DoesNotExposeRefreshTokenInJson()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        using var response = await RefreshAsync(
            client,
            original);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var replacement = GetRefreshToken(response);

        var body = await response.Content.ReadAsStringAsync();
        var json = await ReadJsonAsync(response);

        Assert.DoesNotContain(original, body);
        Assert.DoesNotContain(replacement, body);

        Assert.False(
            json.TryGetProperty("refreshToken", out _));

        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Refresh_NewAccessTokenCanAccessProtectedEndpoint()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        using var response = await RefreshAsync(
            client,
            GetRefreshToken(login));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var json = await ReadJsonAsync(response);

        using var me = await GetMeAsync(
            client,
            json.GetProperty("accessToken").GetString()!);

        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid-token")]
    [InlineData("short")]
    public async Task Refresh_InvalidToken_ReturnsUnauthorized(
        string? token)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        using var response = await RefreshAsync(client, token);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        await using var context = CreateDbContext();

        Assert.Empty(
            await context.RefreshTokens.ToListAsync());
    }

    [Fact]
    public async Task Refresh_UnknownWellFormedToken_IsRejected()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        var unknown = generator.Generate();

        using var response = await RefreshAsync(
            client,
            unknown.RawToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task Refresh_InvalidRequestHeader_DoesNotConsumeToken(
        string? header)
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var token = GetRefreshToken(login);

        using var rejected = await RefreshAsync(
            client,
            token,
            header);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            rejected.StatusCode);

        await using (var context = CreateDbContext())
        {
            var stored = await context.RefreshTokens.SingleAsync();

            Assert.Null(stored.ConsumedAtUtc);
            Assert.Null(stored.RevokedAtUtc);
        }

        using var accepted = await RefreshAsync(client, token);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReusedToken_RevokesEntireSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        using var first = await RefreshAsync(client, original);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var replacement = GetRefreshToken(first);

        using var replay = await RefreshAsync(client, original);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            replay.StatusCode);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.NotNull(session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.RefreshTokenReuse,
            session.RevocationReason);

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(2, tokens.Count);

        Assert.All(
            tokens,
            token => Assert.NotNull(token.RevokedAtUtc));

        using var rejected = await RefreshAsync(
            client,
            replacement);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            rejected.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReplayInvalidatesPreviouslyIssuedJwt()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        using var first = await RefreshAsync(client, original);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        var loginJson = await ReadJsonAsync(login);
        var refreshJson = await ReadJsonAsync(first);

        using var replay = await RefreshAsync(client, original);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            replay.StatusCode);

        using var originalJwt = await GetMeAsync(
            client,
            loginJson.GetProperty("accessToken").GetString()!);

        using var refreshedJwt = await GetMeAsync(
            client,
            refreshJson.GetProperty("accessToken").GetString()!);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            originalJwt.StatusCode);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            refreshedJwt.StatusCode);
    }

    [Fact]
    public async Task Refresh_ReplayDoesNotRevokeOtherDeviceSession()
    {
        await using var app = await CreateApplicationAsync();

        using var firstClient = CreateClient(app);
        using var secondClient = CreateClient(app);

        await RegisterAsync(firstClient);

        using var firstLogin = await LoginAsync(firstClient);
        using var secondLogin = await LoginAsync(secondClient);

        var original = GetRefreshToken(firstLogin);

        using var firstRefresh = await RefreshAsync(
            firstClient,
            original);

        Assert.Equal(
            HttpStatusCode.OK,
            firstRefresh.StatusCode);

        using var replay = await RefreshAsync(
            firstClient,
            original);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            replay.StatusCode);

        using var secondRefresh = await RefreshAsync(
            secondClient,
            GetRefreshToken(secondLogin));

        Assert.Equal(
            HttpStatusCode.OK,
            secondRefresh.StatusCode);

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.Single(
            sessions,
            session => session.RevokedAtUtc != null);

        Assert.Single(
            sessions,
            session => session.RevokedAtUtc == null);
    }

    [Fact]
    public async Task Refresh_MultipleRotations_CreateValidTokenChain()
    {
        await using var app = await CreateApplicationAsync();
        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var current = GetRefreshToken(login);

        for (var index = 0; index < 3; index++)
        {
            using var response = await RefreshAsync(
                client,
                current);

            Assert.Equal(
                HttpStatusCode.OK,
                response.StatusCode);

            current = GetRefreshToken(response);
        }

        await using var context = CreateDbContext();

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(4, tokens.Count);

        Assert.Equal(
            3,
            tokens.Count(token => token.ConsumedAtUtc != null));

        var active = Assert.Single(
            tokens,
            token => token.ConsumedAtUtc == null);

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        Assert.Equal(
            generator.Hash(current),
            active.TokenHash);

        Assert.All(
            tokens,
            token => Assert.Null(token.RevokedAtUtc));

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.All(
            tokens,
            token => Assert.True(
                token.ExpiresAtUtc <= session.ExpiresAtUtc));
    }


    [Fact]
    public async Task Refresh_ConcurrentReuse_RevokesEntireTokenFamily()
    {
        await using var app = await CreateApplicationAsync();

        using var firstClient = CreateClient(app);
        using var secondClient = CreateClient(app);

        await RegisterAsync(firstClient);

        using var login = await LoginAsync(firstClient);

        var original = GetRefreshToken(login);

        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> ExecuteRefreshAsync(
            HttpClient client)
        {
            await gate.Task;

            return await RefreshAsync(client, original);
        }

        var firstTask = ExecuteRefreshAsync(firstClient);
        var secondTask = ExecuteRefreshAsync(secondClient);

        gate.SetResult(true);

        var responses = await Task.WhenAll(
            firstTask,
            secondTask);

        using var first = responses[0];
        using var second = responses[1];

        var successful = Assert.Single(
            responses,
            response => response.StatusCode == HttpStatusCode.OK);

        Assert.Single(
            responses,
            response => response.StatusCode
                == HttpStatusCode.Unauthorized);

        var replacement = GetRefreshToken(successful);

        var refreshed = await ReadJsonAsync(successful);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.NotNull(session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.RefreshTokenReuse,
            session.RevocationReason);

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(2, tokens.Count);

        Assert.Single(
            tokens,
            token => token.ConsumedAtUtc != null);

        Assert.All(
            tokens,
            token => Assert.NotNull(token.RevokedAtUtc));

        using var rejected = await RefreshAsync(
            firstClient,
            replacement);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            rejected.StatusCode);

        using var me = await GetMeAsync(
            firstClient,
            refreshed.GetProperty("accessToken").GetString()!);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);
    }

    [Fact]
    public async Task Refresh_ConcurrentIndependentSessions_BothSucceed()
    {
        await using var app = await CreateApplicationAsync();

        using var firstClient = CreateClient(app);
        using var secondClient = CreateClient(app);

        await RegisterAsync(firstClient);

        using var firstLogin = await LoginAsync(firstClient);
        using var secondLogin = await LoginAsync(secondClient);

        var firstToken = GetRefreshToken(firstLogin);
        var secondToken = GetRefreshToken(secondLogin);

        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> ExecuteRefreshAsync(
            HttpClient client,
            string token)
        {
            await gate.Task;

            return await RefreshAsync(client, token);
        }

        var firstTask = ExecuteRefreshAsync(
            firstClient,
            firstToken);

        var secondTask = ExecuteRefreshAsync(
            secondClient,
            secondToken);

        gate.SetResult(true);

        var responses = await Task.WhenAll(
            firstTask,
            secondTask);

        using var first = responses[0];
        using var second = responses[1];

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        await using var context = CreateDbContext();

        var sessions = await context.AuthenticationSessions
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        Assert.All(
            sessions,
            session => Assert.Null(session.RevokedAtUtc));

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(4, tokens.Count);

        foreach (var session in sessions)
        {
            var family = tokens
                .Where(token => token.SessionId == session.Id)
                .ToArray();

            Assert.Equal(2, family.Length);

            var consumed = Assert.Single(
                family,
                token => token.ConsumedAtUtc != null);

            var active = Assert.Single(
                family,
                token => token.ConsumedAtUtc == null);

            Assert.Equal(
                active.Id,
                consumed.ReplacedByTokenId);

            Assert.All(
                family,
                token => Assert.Null(token.RevokedAtUtc));
        }
    }

    [Fact]
    public async Task Refresh_ConcurrentLogout_LeavesSessionRevoked()
    {
        await using var app = await CreateApplicationAsync();

        using var refreshClient = CreateClient(app);
        using var logoutClient = CreateClient(app);

        await RegisterAsync(refreshClient);

        using var login = await LoginAsync(refreshClient);

        var original = GetRefreshToken(login);

        var json = await ReadJsonAsync(login);

        var accessToken = json
            .GetProperty("accessToken")
            .GetString()!;

        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<HttpResponseMessage> ExecuteRefreshAsync()
        {
            await gate.Task;

            return await RefreshAsync(
                refreshClient,
                original);
        }

        async Task<HttpResponseMessage> ExecuteLogoutAsync()
        {
            await gate.Task;

            using var request = new HttpRequestMessage(
                HttpMethod.Post,
                "/api/auth/logout");

            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer",
                    accessToken);

            return await logoutClient.SendAsync(request);
        }

        var refreshTask = ExecuteRefreshAsync();
        var logoutTask = ExecuteLogoutAsync();

        gate.SetResult(true);

        var responses = await Task.WhenAll(
            refreshTask,
            logoutTask);

        using var refresh = responses[0];
        using var logout = responses[1];

        Assert.Equal(
            HttpStatusCode.NoContent,
            logout.StatusCode);

        Assert.Contains(
            refresh.StatusCode,
            new[]
            {
                HttpStatusCode.OK,
                HttpStatusCode.Unauthorized
            });

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync();

        Assert.NotNull(session.RevokedAtUtc);

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            session.RevocationReason);

        var tokens = await context.RefreshTokens.ToListAsync();

        Assert.Equal(
            refresh.StatusCode == HttpStatusCode.OK ? 2 : 1,
            tokens.Count);

        Assert.All(
            tokens,
            token => Assert.NotNull(token.RevokedAtUtc));

        using var me = await GetMeAsync(
            refreshClient,
            accessToken);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            me.StatusCode);

        if (refresh.StatusCode == HttpStatusCode.OK)
        {
            var replacement = GetRefreshToken(refresh);

            using var rejected = await RefreshAsync(
                refreshClient,
                replacement);

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                rejected.StatusCode);

            var refreshed = await ReadJsonAsync(refresh);

            using var refreshedMe = await GetMeAsync(
                refreshClient,
                refreshed.GetProperty("accessToken").GetString()!);

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                refreshedMe.StatusCode);
        }
    }
    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now =
            DateTimeOffset.FromUnixTimeSeconds(
                DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public void Advance(TimeSpan amount)
        {
            _now = _now.Add(amount);
        }

        public void Set(DateTime utcNow)
        {
            _now = new DateTimeOffset(utcNow);
        }
    }

    private static async Task<AuthenticationResult> RefreshServiceAsync(
        WebApplication app,
        string token)
    {
        await using var scope =
            app.Services.CreateAsyncScope();

        var service = scope.ServiceProvider
            .GetRequiredService<IRefreshTokenService>();

        return await service.RefreshAsync(token);
    }

    private static async Task AssertTestDatabaseAsync(
        FinSightDbContext context)
    {
        var database = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT current_database() AS "Value"
                """)
            .SingleAsync();

        Assert.Equal("finsight_test", database);
    }

    private static void AssertConstraintViolation(
        DbUpdateException exception,
        string constraintName)
    {
        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            postgresException.SqlState);

        Assert.Equal(
            constraintName,
            postgresException.ConstraintName);
    }
    [Fact]
    public async Task Refresh_Atomicity_RollsBackWhenConsumptionFails()
    {
        var clock = new TestClock();

        await using var app =
            await CreateApplicationAsync(clock);

        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        await using var context = CreateDbContext();

        await AssertTestDatabaseAsync(context);

        var sessionBefore = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        var tokenBefore = await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync();

        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE refresh_tokens
            ADD CONSTRAINT ck_test_rotation_failure
            CHECK (consumed_at_utc IS NULL);
            """);

        try
        {
            clock.Advance(TimeSpan.FromMinutes(1));

            var exception =
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => RefreshServiceAsync(app, original));

            AssertConstraintViolation(
                exception,
                "ck_test_rotation_failure");

            await using var verification = CreateDbContext();

            var sessionAfter = await verification
                .AuthenticationSessions
                .AsNoTracking()
                .SingleAsync();

            var tokenAfter = await verification.RefreshTokens
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(
                sessionBefore.LastActivityAtUtc,
                sessionAfter.LastActivityAtUtc);

            Assert.Equal(tokenBefore.Id, tokenAfter.Id);

            Assert.Equal(
                tokenBefore.TokenHash,
                tokenAfter.TokenHash);

            Assert.Null(tokenAfter.ConsumedAtUtc);
            Assert.Null(tokenAfter.ReplacedByTokenId);
            Assert.Null(tokenAfter.RevokedAtUtc);

            Assert.Null(sessionAfter.RevokedAtUtc);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE refresh_tokens
                DROP CONSTRAINT IF EXISTS ck_test_rotation_failure;
                """);
        }

        using var retry = await RefreshAsync(
            client,
            original);

        Assert.Equal(
            HttpStatusCode.OK,
            retry.StatusCode);

        await using var finalContext = CreateDbContext();

        Assert.Equal(
            2,
            await finalContext.RefreshTokens.CountAsync());
    }
    [Fact]
    public async Task Logout_Atomicity_RollsBackWhenTokenRevocationFails()
    {
        var clock = new TestClock();

        await using var app =
            await CreateApplicationAsync(clock);

        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        clock.Advance(TimeSpan.FromMinutes(1));

        using var refresh = await RefreshAsync(
            client,
            GetRefreshToken(login));

        Assert.Equal(
            HttpStatusCode.OK,
            refresh.StatusCode);

        await using var context = CreateDbContext();

        await AssertTestDatabaseAsync(context);

        var session = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        await context.Database.ExecuteSqlRawAsync(
            """
            ALTER TABLE refresh_tokens
            ADD CONSTRAINT ck_test_revocation_failure
            CHECK (revoked_at_utc IS NULL);
            """);

        try
        {
            clock.Advance(TimeSpan.FromMinutes(1));

            var exception =
                await Assert.ThrowsAsync<DbUpdateException>(
                    async () =>
                    {
                        await using var scope =
                            app.Services.CreateAsyncScope();

                        var service = scope.ServiceProvider
                            .GetRequiredService<ISessionManagementService>();

                        await service.LogoutAsync(
                            session.UserId,
                            session.Id,
                            CancellationToken.None);
                    });

            AssertConstraintViolation(
                exception,
                "ck_test_revocation_failure");

            await using var verification = CreateDbContext();

            var persistedSession = await verification
                .AuthenticationSessions
                .AsNoTracking()
                .SingleAsync();

            Assert.Null(persistedSession.RevokedAtUtc);

            Assert.Equal(
                session.RevocationReason,
                persistedSession.RevocationReason);

            var tokens = await verification.RefreshTokens
                .AsNoTracking()
                .ToListAsync();

            Assert.Equal(2, tokens.Count);

            Assert.All(
                tokens,
                token => Assert.Null(token.RevokedAtUtc));

            var consumed = Assert.Single(
                tokens,
                token => token.ConsumedAtUtc != null);

            var active = Assert.Single(
                tokens,
                token => token.ConsumedAtUtc == null);

            Assert.Equal(
                active.Id,
                consumed.ReplacedByTokenId);
        }
        finally
        {
            await context.Database.ExecuteSqlRawAsync(
                """
                ALTER TABLE refresh_tokens
                DROP CONSTRAINT IF EXISTS ck_test_revocation_failure;
                """);
        }

        await using (var scope = app.Services.CreateAsyncScope())
        {
            var service = scope.ServiceProvider
                .GetRequiredService<ISessionManagementService>();

            await service.LogoutAsync(
                session.UserId,
                session.Id,
                CancellationToken.None);
        }

        await using var finalContext = CreateDbContext();

        var revokedSession = await finalContext
            .AuthenticationSessions
            .SingleAsync();

        Assert.NotNull(revokedSession.RevokedAtUtc);

        var revokedTokens = await finalContext.RefreshTokens
            .ToListAsync();

        Assert.All(
            revokedTokens,
            token => Assert.NotNull(token.RevokedAtUtc));
    }
    [Theory]
    [InlineData("refresh-expired")]
    [InlineData("session-expired")]
    [InlineData("clock-backward")]
    public async Task Refresh_Expiration_RejectsAtClockBoundary(
        string scenario)
    {
        var clock = new TestClock();

        await using var app =
            await CreateApplicationAsync(clock);

        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var original = GetRefreshToken(login);

        await using var context = CreateDbContext();

        var token = await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync();

        var session = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        switch (scenario)
        {
            case "refresh-expired":
                clock.Set(token.ExpiresAtUtc);
                break;

            case "session-expired":
                clock.Set(session.ExpiresAtUtc);
                break;

            case "clock-backward":
                clock.Set(
                    token.CreatedAtUtc.AddSeconds(-1));
                break;

            default:
                throw new ArgumentOutOfRangeException(
                    nameof(scenario));
        }

        using var response = await RefreshAsync(
            client,
            original);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);

        await using var verification = CreateDbContext();

        var persistedToken = await verification.RefreshTokens
            .AsNoTracking()
            .SingleAsync();

        var persistedSession = await verification
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(token.Id, persistedToken.Id);

        Assert.Null(persistedToken.ConsumedAtUtc);
        Assert.Null(persistedToken.ReplacedByTokenId);
        Assert.Null(persistedToken.RevokedAtUtc);

        Assert.Equal(
            session.LastActivityAtUtc,
            persistedSession.LastActivityAtUtc);
    }
    [Fact]
    public async Task Refresh_Expiration_CapsReplacementAtAbsoluteSessionLimit()
    {
        var clock = new TestClock();

        await using var app =
            await CreateApplicationAsync(clock);

        using var client = CreateClient(app);

        await RegisterAsync(client);

        using var login = await LoginAsync(client);

        var current = GetRefreshToken(login);

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        clock.Set(session.CreatedAtUtc);

        var targetTime =
            session.ExpiresAtUtc.AddMinutes(-2);

        while (
            clock.GetUtcNow().UtcDateTime.AddDays(6)
            < targetTime)
        {
            clock.Advance(TimeSpan.FromDays(6));

            using var refresh = await RefreshAsync(
                client,
                current);

            Assert.Equal(
                HttpStatusCode.OK,
                refresh.StatusCode);

            current = GetRefreshToken(refresh);
        }

        clock.Set(targetTime);

        using var finalRefresh = await RefreshAsync(
            client,
            current);

        Assert.Equal(
            HttpStatusCode.OK,
            finalRefresh.StatusCode);

        var replacement = GetRefreshToken(finalRefresh);

        var json = await ReadJsonAsync(finalRefresh);

        Assert.Equal(
            session.Id,
            json.GetProperty("sessionId").GetGuid());

        Assert.Equal(
            session.ExpiresAtUtc,
            json.GetProperty("expiresAtUtc").GetDateTime());

        await using var verification = CreateDbContext();

        var generator = app.Services
            .GetRequiredService<RefreshTokenGenerator>();

        var replacementHash = generator.Hash(replacement);

        var activeToken = await verification.RefreshTokens
            .AsNoTracking()
            .SingleAsync(
                token => token.TokenHash == replacementHash);

        Assert.Equal(
            session.ExpiresAtUtc,
            activeToken.ExpiresAtUtc);

        Assert.Null(activeToken.ConsumedAtUtc);
        Assert.Null(activeToken.RevokedAtUtc);

        var persistedSession = await verification
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(
            session.ExpiresAtUtc,
            persistedSession.ExpiresAtUtc);

        clock.Set(session.ExpiresAtUtc);

        using var expired = await RefreshAsync(
            client,
            replacement);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            expired.StatusCode);
    }
}
