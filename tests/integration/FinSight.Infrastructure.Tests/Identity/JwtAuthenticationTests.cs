
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class JwtAuthenticationTests
    : IntegrationTestBase
{
    public JwtAuthenticationTests(PostgreSqlFixture fixture)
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

        builder.Services.AddInfrastructure(
            builder.Configuration);

        builder.Services.AddFinSightJwtAuthentication(
            builder.Configuration);

        var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapGet("/public", () => "Public")
            .AllowAnonymous();

        app.MapGet("/protected", () => "Authenticated");

        app.MapGet("/admin", () => "Administrator")
            .RequireAuthorization(policy =>
                policy.RequireRole(ApplicationRoles.Admin));

        await app.StartAsync();

        return app;
    }

    private async Task<AuthenticationSession> SeedAsync(
        string roleName)
    {
        await using var context = CreateDbContext();

        var user = TestDataFactory.CreateUser();

        user.LockoutEnabled = true;

        var role = await context.Roles.SingleOrDefaultAsync(
            item => item.Name == roleName);

        if (role is null)
        {
            role = new IdentityRole<Guid>
            {
                Id = Guid.NewGuid(),
                Name = roleName,
                NormalizedName = roleName.ToUpperInvariant()
            };

            context.Roles.Add(role);
        }

        var session = new AuthenticationSession(
            user.Id,
            DateTime.UtcNow.AddMinutes(-1));

        context.Users.Add(user);

        context.Set<IdentityUserRole<Guid>>().Add(
            new IdentityUserRole<Guid>
            {
                UserId = user.Id,
                RoleId = role.Id
            });

        context.AuthenticationSessions.Add(session);

        await context.SaveChangesAsync();

        return session;
    }

    private static string GenerateToken(
        WebApplication app,
        AuthenticationSession session,
        string role,
        DateTime? issuedAt = null)
    {
        var generator = app.Services
            .GetRequiredService<IAccessTokenGenerator>();

        return generator.Generate(
            session.UserId,
            session.Id,
            session.ExpiresAtUtc,
            [role],
            issuedAt ?? DateTime.UtcNow)
            .AccessToken;
    }

    private static void SetBearerToken(
        HttpClient client,
        string token)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", token);
    }

    [Fact]
    public async Task PublicEndpoint_AllowsAnonymousRequest()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/public");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_RejectsAnonymousRequest()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/protected");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_AcceptsValidToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.User);

        SetBearerToken(
            client,
            GenerateToken(app, session, ApplicationRoles.User));

        using var response = await client.GetAsync("/protected");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_RejectsMalformedToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        SetBearerToken(client, "invalid-token");

        using var response = await client.GetAsync("/protected");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_RejectsExpiredToken()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.User);

        SetBearerToken(
            client,
            GenerateToken(
                app,
                session,
                ApplicationRoles.User,
                DateTime.UtcNow.AddHours(-1)));

        using var response = await client.GetAsync("/protected");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_RejectsWrongSigningKey()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.User);

        var settings = new JwtSettings(
            Convert.ToBase64String(
                RandomNumberGenerator.GetBytes(32)));

        var generator = new JwtAccessTokenGenerator(settings);

        var token = generator.Generate(
            session.UserId,
            session.Id,
            session.ExpiresAtUtc,
            [ApplicationRoles.User],
            DateTime.UtcNow);

        SetBearerToken(client, token.AccessToken);

        using var response = await client.GetAsync("/protected");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task ProtectedEndpoint_RejectsRevokedSession()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.User);

        SetBearerToken(
            client,
            GenerateToken(app, session, ApplicationRoles.User));

        using var initial = await client.GetAsync("/protected");

        Assert.Equal(HttpStatusCode.OK, initial.StatusCode);

        await using (var context = CreateDbContext())
        {
            var stored = await context.AuthenticationSessions
                .SingleAsync(item => item.Id == session.Id);

            stored.Revoke(
                SessionRevocationReason.UserLogout,
                DateTime.UtcNow);

            await context.SaveChangesAsync();
        }

        using var response = await client.GetAsync("/protected");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsAnonymousRequest()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        using var response = await client.GetAsync("/admin");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsRegularUser()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.User);

        SetBearerToken(
            client,
            GenerateToken(app, session, ApplicationRoles.User));

        using var response = await client.GetAsync("/admin");

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_AcceptsAdministrator()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.Admin);

        SetBearerToken(
            client,
            GenerateToken(app, session, ApplicationRoles.Admin));

        using var response = await client.GetAsync("/admin");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AdminEndpoint_RejectsForgedRole()
    {
        await using var app = await CreateApplicationAsync();
        using var client = app.GetTestClient();

        var session = await SeedAsync(ApplicationRoles.User);

        SetBearerToken(
            client,
            GenerateToken(app, session, ApplicationRoles.Admin));

        using var response = await client.GetAsync("/admin");

        Assert.Equal(
            HttpStatusCode.Unauthorized,
            response.StatusCode);
    }
}
