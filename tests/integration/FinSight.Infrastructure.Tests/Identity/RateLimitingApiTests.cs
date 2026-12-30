using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using FinSight.Api.Controllers;
using FinSight.Api.Middleware;
using FinSight.Api.Security;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity;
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

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class RateLimitingApiTests(
    PostgreSqlFixture fixture)
    : IntegrationTestBase(fixture)
{
    private const string Password =
        "FinSight!RateLimiting2027#";

    private async Task<WebApplication> CreateApplicationAsync(
        string policy,
        int limit = 2)
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = "Testing"
            });

        builder.Logging.ClearProviders();

        builder.Configuration.Sources.Clear();

        var configuration = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] =
                Fixture.GetConnectionString(),

            ["Jwt:SigningKeyBase64"] =
                Convert.ToBase64String(
                    RandomNumberGenerator.GetBytes(32)),

            ["Google:ClientId"] =
                "123456789-finsight-test.apps.googleusercontent.com",

            ["RateLimiting:PreAuthentication"] = "100",
            ["RateLimiting:General"] = "100",
            ["RateLimiting:Register"] = "100",
            ["RateLimiting:Login"] = "100",
            ["RateLimiting:GoogleChallenge"] = "100",
            ["RateLimiting:GoogleLogin"] = "100",
            ["RateLimiting:Refresh"] = "100",
            ["RateLimiting:AdministrativeRead"] = "100",
            ["RateLimiting:AdministrativeWrite"] = "100"
        };

        configuration[$"RateLimiting:{policy}"] =
            limit.ToString(
                System.Globalization.CultureInfo.InvariantCulture);

        builder.Configuration.AddInMemoryCollection(configuration);

        builder.WebHost.UseTestServer();

        builder.Services
            .AddControllers()
            .AddApplicationPart(typeof(AuthController).Assembly);

        builder.Services.AddHealthChecks();

        builder.Services.AddInfrastructure(
            builder.Configuration);

        builder.Services.AddFinSightJwtAuthentication(
            builder.Configuration);

        builder.Services.AddFinSightGoogleAuthentication(
            builder.Configuration);

        builder.Services.AddFinSightRateLimiting(
            builder.Configuration);

        var app = builder.Build();

        await using (var scope =
            app.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>()
                .InitializeAsync();
        }

        app.UseRouting();

        // Test-only simulation of the transport-level client IP.
        app.Use(async (context, next) =>
        {
            var value = context.Request.Headers[
                "X-Test-Remote-IP"].ToString();

            context.Connection.RemoteIpAddress =
                IPAddress.TryParse(value, out var address)
                    ? address
                    : IPAddress.Loopback;

            await next(context);
        });

        app.UseMiddleware<
            PreAuthenticationRateLimitMiddleware>();

        app.UseAuthentication();

        app.UseRateLimiter();

        app.UseMiddleware<
            AdministrativeSecurityAuditMiddleware>();

        app.UseAuthorization();

        app.MapControllers();

        app.MapHealthChecks("/health")
            .AllowAnonymous();

        await app.StartAsync();

        return app;
    }

    private static HttpClient CreateClient(
        WebApplication app,
        string ip = "192.0.2.10")
    {
        var client = app.GetTestClient();

        client.BaseAddress =
            new Uri("https://localhost");

        client.DefaultRequestHeaders
            .TryAddWithoutValidation(
                "X-Test-Remote-IP", ip);

        return client;
    }

    private static async Task AssertRateLimitedAsync(
        HttpResponseMessage response)
    {
        Assert.Equal(
            HttpStatusCode.TooManyRequests,
            response.StatusCode);

        Assert.True(
            response.Headers.CacheControl?.NoStore);

        Assert.True(
            response.Headers.TryGetValues(
                "Retry-After", out var values));

        Assert.True(
            int.TryParse(
                Assert.Single(values!),
                out var seconds));

        Assert.True(seconds > 0);

        using var json = JsonDocument.Parse(
            await response.Content.ReadAsStringAsync());

        Assert.Equal(
            "RateLimitExceeded",
            json.RootElement
                .GetProperty("code")
                .GetString());

        Assert.False(
            response.Headers.Contains("Set-Cookie"));
    }

    private static async Task<string> CreateAccountAsync(
        WebApplication app,
        HttpClient client,
        bool administrator = false)
    {
        var email = $"{Guid.NewGuid():N}@example.test";

        await using (var scope =
            app.Services.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<
                    UserManager<ApplicationUser>>();

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                Email = email,
                UserName = email,
                EmailConfirmed = true,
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
                        user,
                        ApplicationRoles.Admin)).Succeeded);
            }
        }

        using var login = await client.PostAsJsonAsync(
            "/api/auth/login",
            new { email, password = Password });

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using var json = JsonDocument.Parse(
            await login.Content.ReadAsStringAsync());

        return json.RootElement
            .GetProperty("accessToken")
            .GetString()!;
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        object? body = null,
        string? token = null)
    {
        using var request =
            new HttpRequestMessage(method, path);

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        if (token is not null)
        {
            request.Headers.Authorization =
                new AuthenticationHeaderValue(
                    "Bearer", token);
        }

        if (path == "/api/auth/refresh")
        {
            request.Headers.TryAddWithoutValidation(
                "X-FinSight-Request", "refresh");
        }

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Register_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("Register");

        using var client = CreateClient(app);

        for (var i = 0; i < 3; i++)
        {
            using var response =
                await client.PostAsJsonAsync(
                    "/api/auth/register",
                    new
                    {
                        email = $"user{i}@example.test",
                        password = Password
                    });

            if (i < 2)
            {
                Assert.Equal(
                    HttpStatusCode.Created,
                    response.StatusCode);
            }
            else
            {
                await AssertRateLimitedAsync(response);
            }
        }

        await using var context = CreateDbContext();

        Assert.Equal(
            2, await context.Users.CountAsync());

        Assert.Equal(
            2, await context.UserRoles.CountAsync());
    }

    [Fact]
    public async Task Login_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("Login");

        using var client = CreateClient(app);

        for (var i = 0; i < 3; i++)
        {
            using var response =
                await client.PostAsJsonAsync(
                    "/api/auth/login",
                    new
                    {
                        email = "unknown@example.test",
                        password = Password
                    });

            if (i < 2)
            {
                Assert.Equal(
                    HttpStatusCode.Unauthorized,
                    response.StatusCode);
            }
            else
            {
                await AssertRateLimitedAsync(response);
            }
        }

        await using var context = CreateDbContext();

        Assert.Equal(
            0, await context.AuthenticationSessions.CountAsync());

        Assert.Equal(
            0, await context.RefreshTokens.CountAsync());
    }

    [Fact]
    public async Task GoogleChallenge_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("GoogleChallenge");

        using var client = CreateClient(app);

        for (var i = 0; i < 3; i++)
        {
            using var response = await client.PostAsync(
                "/api/auth/google/challenge", null);

            if (i < 2)
            {
                Assert.Equal(
                    HttpStatusCode.OK,
                    response.StatusCode);
            }
            else
            {
                await AssertRateLimitedAsync(response);
            }
        }

        await using var context = CreateDbContext();

        Assert.Equal(
            2,
            await context.GoogleAuthenticationChallenges
                .CountAsync());
    }

    [Fact]
    public async Task GoogleLogin_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("GoogleLogin");

        using var client = CreateClient(app);

        for (var i = 0; i < 3; i++)
        {
            using var response =
                await client.PostAsJsonAsync(
                    "/api/auth/google",
                    new { idToken = "" });

            if (i < 2)
            {
                Assert.Equal(
                    HttpStatusCode.BadRequest,
                    response.StatusCode);
            }
            else
            {
                await AssertRateLimitedAsync(response);
            }
        }

        await using var context = CreateDbContext();

        Assert.Equal(
            0, await context.Users.CountAsync());

        Assert.Equal(
            0, await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task Refresh_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("Refresh");

        using var client = CreateClient(app);

        for (var i = 0; i < 3; i++)
        {
            using var response = await SendAsync(
                client,
                HttpMethod.Post,
                "/api/auth/refresh");

            if (i < 2)
            {
                Assert.Equal(
                    HttpStatusCode.Unauthorized,
                    response.StatusCode);
            }
            else
            {
                await AssertRateLimitedAsync(response);
            }
        }
    }

    [Fact]
    public async Task AdministrativeRead_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("AdministrativeRead");

        using var client = CreateClient(app);

        var token = await CreateAccountAsync(
            app, client, administrator: true);

        for (var i = 0; i < 3; i++)
        {
            using var response = await SendAsync(
                client,
                HttpMethod.Get,
                "/api/admin/users",
                token: token);

            if (i < 2)
            {
                Assert.Equal(
                    HttpStatusCode.OK,
                    response.StatusCode);
            }
            else
            {
                await AssertRateLimitedAsync(response);
            }
        }
    }

    [Fact]
    public async Task AdministrativeWrite_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync("AdministrativeWrite");

        using var client = CreateClient(app);

        var token = await CreateAccountAsync(
            app, client, administrator: true);

        await CreateAccountAsync(app, client);

        Guid targetId;

        await using (var context = CreateDbContext())
        {
            var adminRole = await context.Roles.SingleAsync(
                role => role.Name == ApplicationRoles.Admin);

            var adminId = await context.UserRoles
                .Where(role => role.RoleId == adminRole.Id)
                .Select(role => role.UserId)
                .SingleAsync();

            targetId = await context.Users
                .Where(user => user.Id != adminId)
                .Select(user => user.Id)
                .SingleAsync();
        }

        var body = new
        {
            reason = "Rate limiting integration test.",
            isIndefinite = true
        };

        using var locked = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/admin/users/{targetId}/lock",
            body,
            token);

        Assert.Equal(HttpStatusCode.OK, locked.StatusCode);

        using var unlocked = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/admin/users/{targetId}/unlock",
            body,
            token);

        Assert.Equal(HttpStatusCode.OK, unlocked.StatusCode);

        using var rejected = await SendAsync(
            client,
            HttpMethod.Post,
            $"/api/admin/users/{targetId}/lock",
            body,
            token);

        await AssertRateLimitedAsync(rejected);

        await using var verification = CreateDbContext();

        Assert.Empty(
            await verification.AdministrativeLocks
                .ToListAsync());

        Assert.Equal(
            2,
            await verification.AdministrativeAuditEntries
                .CountAsync());
    }

    [Fact]
    public async Task PreAuthentication_ExcessRequests_Returns429()
    {
        await using var app =
            await CreateApplicationAsync(
                "PreAuthentication");

        using var client = CreateClient(app);

        for (var i = 0; i < 2; i++)
        {
            using var response =
                await client.GetAsync("/health");

            Assert.Equal(
                HttpStatusCode.OK,
                response.StatusCode);
        }

        using var rejected = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/auth/me",
            token: "invalid-jwt");

        await AssertRateLimitedAsync(rejected);
    }

    [Fact]
    public async Task DifferentIps_HaveIndependentLimits()
    {
        await using var app =
            await CreateApplicationAsync("Login", 1);

        using var first =
            CreateClient(app, "192.0.2.10");

        using var second =
            CreateClient(app, "192.0.2.20");

        var body = new
        {
            email = "unknown@example.test",
            password = Password
        };

        using var accepted =
            await first.PostAsJsonAsync(
                "/api/auth/login", body);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            accepted.StatusCode);

        using var rejected =
            await first.PostAsJsonAsync(
                "/api/auth/login", body);

        await AssertRateLimitedAsync(rejected);

        using var independent =
            await second.PostAsJsonAsync(
                "/api/auth/login", body);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            independent.StatusCode);
    }

    [Fact]
    public async Task DifferentUsers_HaveIndependentLimits()
    {
        await using var app =
            await CreateApplicationAsync(
                "AdministrativeRead", 1);

        using var client = CreateClient(app);

        var first = await CreateAccountAsync(
            app, client, administrator: true);

        var second = await CreateAccountAsync(
            app, client, administrator: true);

        using var accepted = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/admin/users",
            token: first);

        Assert.Equal(
            HttpStatusCode.OK,
            accepted.StatusCode);

        using var rejected = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/admin/users",
            token: first);

        await AssertRateLimitedAsync(rejected);

        using var independent = await SendAsync(
            client,
            HttpMethod.Get,
            "/api/admin/users",
            token: second);

        Assert.Equal(
            HttpStatusCode.OK,
            independent.StatusCode);
    }

    [Theory]
    [InlineData("X-Forwarded-For")]
    [InlineData("X-Real-IP")]
    [InlineData("Forwarded")]
    public async Task SpoofedIpHeaders_CannotBypassLimits(
        string header)
    {
        await using var app =
            await CreateApplicationAsync("Login", 1);

        using var client = CreateClient(app);

        var body = new
        {
            email = "unknown@example.test",
            password = Password
        };

        using var first = await client.PostAsJsonAsync(
            "/api/auth/login", body);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            first.StatusCode);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/auth/login");

        request.Content = JsonContent.Create(body);

        request.Headers.TryAddWithoutValidation(
            header,
            header == "Forwarded"
                ? "for=198.51.100.20"
                : "198.51.100.20");

        using var rejected =
            await client.SendAsync(request);

        await AssertRateLimitedAsync(rejected);
    }

    [Theory]
    [InlineData("192.0.2.10", "::ffff:192.0.2.10")]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2::2")]
    public async Task EquivalentIpPartitions_ShareLimits(
        string firstIp,
        string secondIp)
    {
        await using var app =
            await CreateApplicationAsync("Login", 1);

        using var first = CreateClient(app, firstIp);
        using var second = CreateClient(app, secondIp);

        var body = new
        {
            email = "unknown@example.test",
            password = Password
        };

        using var accepted =
            await first.PostAsJsonAsync(
                "/api/auth/login", body);

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            accepted.StatusCode);

        using var rejected =
            await second.PostAsJsonAsync(
                "/api/auth/login", body);

        await AssertRateLimitedAsync(rejected);
    }

    [Fact]
    public async Task GeneralLimit_AppliesAcrossEndpoints()
    {
        await using var app =
            await CreateApplicationAsync("General", 2);

        using var client = CreateClient(app);

        using var first = await client.GetAsync(
            "/api/auth/me");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            first.StatusCode);

        using var second = await client.PostAsJsonAsync(
            "/api/auth/login",
            new
            {
                email = "unknown@example.test",
                password = Password
            });

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            second.StatusCode);

        using var rejected = await client.PostAsync(
            "/api/auth/google/challenge", null);

        await AssertRateLimitedAsync(rejected);

        await using var context = CreateDbContext();

        Assert.Equal(
            0,
            await context.GoogleAuthenticationChallenges
                .CountAsync());
    }
}
