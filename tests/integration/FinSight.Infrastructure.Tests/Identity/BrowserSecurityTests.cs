using System.Net;
using FinSight.Api.Middleware;
using FinSight.Api.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

public sealed class BrowserSecurityTests
{
    private const string AllowedOrigin =
        "https://localhost:5173";

    private const string ApiOrigin =
        "https://localhost:7082";

    private static async Task<WebApplication> CreateApplicationAsync()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = "Testing"
            });

        builder.WebHost.UseTestServer();

        builder.Configuration.Sources.Clear();

        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["BrowserSecurity:AllowedOrigins:0"] =
                    AllowedOrigin,
                ["BrowserSecurity:AllowedOrigins:1"] =
                    ApiOrigin
            });

        builder.Services.AddFinSightCors(
            builder.Configuration);

        var app = builder.Build();

        app.UseRouting();

        app.UseCors(FinSightCors.PolicyName);

        app.UseMiddleware<
            BrowserRequestSecurityMiddleware>();

        app.MapGet("/api/test", () => Results.Ok());

        app.MapPost("/api/test", () => Results.Ok());

        app.MapPost(
            "/api/auth/refresh",
            () => Results.Ok());

        app.MapPost("/api/auth/test", () => Results.Ok());

        await app.StartAsync();

        return app;
    }

    private static HttpRequestMessage CreateRequest(
        HttpMethod method,
        string path,
        string? origin = null,
        string? requestHeader = null,
        string? fetchSite = null)
    {
        var request = new HttpRequestMessage(
            method,
            path);

        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "Origin",
                origin);
        }

        if (requestHeader is not null)
        {
            request.Headers.TryAddWithoutValidation(
                FinSightCors.RequestHeader,
                requestHeader);
        }

        if (fetchSite is not null)
        {
            request.Headers.TryAddWithoutValidation(
                "Sec-Fetch-Site",
                fetchSite);
        }

        return request;
    }

    [Theory]
    [InlineData(AllowedOrigin)]
    [InlineData(ApiOrigin)]
    public async Task AllowedOrigin_ReturnsCorsHeaders(
        string origin)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Get,
            "/api/test",
            origin);

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.OK,
            response.StatusCode);

        Assert.Equal(
            origin,
            Assert.Single(
                response.Headers.GetValues(
                    "Access-Control-Allow-Origin")));

        Assert.Equal(
            "true",
            Assert.Single(
                response.Headers.GetValues(
                    "Access-Control-Allow-Credentials")));
    }

    [Fact]
    public async Task UntrustedOrigin_DoesNotReceiveCorsPermission()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Get,
            "/api/test",
            "https://untrusted.example");

        using var response =
            await client.SendAsync(request);

        Assert.False(
            response.Headers.Contains(
                "Access-Control-Allow-Origin"));
    }

    [Fact]
    public async Task AllowedPreflight_ReturnsCorsPermission()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Options,
            "/api/test",
            AllowedOrigin);

        request.Headers.TryAddWithoutValidation(
            "Access-Control-Request-Method",
            "POST");

        request.Headers.TryAddWithoutValidation(
            "Access-Control-Request-Headers",
            "content-type,x-finsight-request");

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.NoContent,
            response.StatusCode);

        Assert.Equal(
            AllowedOrigin,
            Assert.Single(
                response.Headers.GetValues(
                    "Access-Control-Allow-Origin")));

        var allowedHeaders = string.Join(
            ",",
            response.Headers.GetValues(
                "Access-Control-Allow-Headers"));

        Assert.Contains(
            "x-finsight-request",
            allowedHeaders.ToLowerInvariant());
    }

    [Fact]
    public async Task UntrustedPreflight_DoesNotReceiveCorsPermission()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Options,
            "/api/test",
            "https://untrusted.example");

        request.Headers.TryAddWithoutValidation(
            "Access-Control-Request-Method",
            "POST");

        using var response =
            await client.SendAsync(request);

        Assert.False(
            response.Headers.Contains(
                "Access-Control-Allow-Origin"));
    }

    [Theory]
    [InlineData(AllowedOrigin, "browser", "same-site", 200)]
    [InlineData(ApiOrigin, "browser", "same-origin", 200)]
    [InlineData(AllowedOrigin, null, "same-site", 403)]
    [InlineData(AllowedOrigin, "invalid", "same-site", 403)]
    [InlineData(AllowedOrigin, "refresh", "same-site", 403)]
    [InlineData(AllowedOrigin, "browser", "cross-site", 403)]
    [InlineData("https://untrusted.example", "browser", null, 403)]
    [InlineData("http://localhost:5173", "browser", null, 403)]
    [InlineData("null", "browser", null, 403)]
    [InlineData(null, null, "same-origin", 403)]
    [InlineData(null, null, null, 200)]
    public async Task BrowserMutation_EnforcesSecurityPolicy(
        string? origin,
        string? header,
        string? fetchSite,
        int expectedStatus)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Post,
            "/api/test",
            origin,
            header,
            fetchSite);

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            expectedStatus,
            (int)response.StatusCode);

        if (expectedStatus == 403)
        {
            var body =
                await response.Content.ReadAsStringAsync();

            Assert.Contains(
                "BrowserRequestRejected",
                body);

            Assert.True(
                response.Headers.CacheControl?.NoStore);
        }
    }

    [Theory]
    [InlineData("refresh", 200)]
    [InlineData("browser", 403)]
    [InlineData(null, 403)]
    public async Task BrowserRefresh_RequiresRefreshHeader(
        string? header,
        int expectedStatus)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Post,
            "/api/auth/refresh",
            AllowedOrigin,
            header,
            "same-site");

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            expectedStatus,
            (int)response.StatusCode);
    }

    [Fact]
    public async Task DuplicateRequestHeaders_AreRejected()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Post,
            "/api/test",
            AllowedOrigin);

        request.Headers.TryAddWithoutValidation(
            FinSightCors.RequestHeader,
            new[] { "browser", "browser" });

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("http://localhost:5173")]
    [InlineData("https://localhost:5173/")]
    [InlineData("https://localhost:5173/path")]
    [InlineData("https://localhost:5173?query=1")]
    [InlineData("https://user@example.com")]
    public void InvalidConfiguredOrigins_AreRejected(
        string origin)
    {
        var settings = new BrowserSecuritySettings
        {
            AllowedOrigins = [origin]
        };

        Assert.Throws<InvalidOperationException>(
            settings.Validate);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthenticationCookies_UseSecureAttributes(
        bool refresh)
    {
        var context = new DefaultHttpContext();

        var expiresAtUtc =
            DateTime.UtcNow.AddMinutes(5);

        if (refresh)
        {
            AuthenticationCookies.AppendRefresh(
                context.Response,
                "test-token",
                expiresAtUtc);
        }
        else
        {
            AuthenticationCookies.AppendChallenge(
                context.Response,
                "test-binding",
                expiresAtUtc);
        }

        var cookie = Assert.Single(
            context.Response.Headers.SetCookie.ToArray());

        Assert.NotNull(cookie);

        var normalized = cookie.ToLowerInvariant();

        Assert.Contains("; secure", normalized);
        Assert.Contains("; httponly", normalized);
        Assert.Contains("samesite=strict", normalized);
        Assert.Contains("expires=", normalized);
        Assert.DoesNotContain("domain=", normalized);

        Assert.Contains(
            refresh
                ? "path=/api/auth;"
                : "path=/api/auth/google;",
            normalized);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AuthenticationCookieDeletion_PreservesSecurityAttributes(
        bool refresh)
    {
        var context = new DefaultHttpContext();

        if (refresh)
        {
            AuthenticationCookies.DeleteRefresh(
                context.Response);
        }
        else
        {
            AuthenticationCookies.DeleteChallenge(
                context.Response);
        }

        var cookie = Assert.Single(
            context.Response.Headers.SetCookie.ToArray());

        Assert.NotNull(cookie);

        var normalized = cookie.ToLowerInvariant();

        Assert.Contains("; secure", normalized);
        Assert.Contains("; httponly", normalized);
        Assert.Contains("samesite=strict", normalized);
        Assert.Contains("expires=", normalized);
        Assert.DoesNotContain("domain=", normalized);

        Assert.Contains(
            refresh
                ? "path=/api/auth;"
                : "path=/api/auth/google;",
            normalized);
    }

    [Theory]
    [InlineData("/api/auth/register")]
    [InlineData("/api/auth/login")]
    [InlineData("/api/auth/google")]
    [InlineData("/api/auth/google/challenge")]
    [InlineData("/api/auth/logout")]
    [InlineData("/api/auth/logout-all")]
    [InlineData("/api/auth/change-password")]
    [InlineData("/api/auth/refresh")]
    [InlineData("/api/auth/refresh/")]
    [InlineData("/API/AUTH/LOGIN")]
    public async Task AuthenticationMutation_WithoutBrowserMetadata_RequiresHeader(
        string path)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Post,
            path);

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);

        var body =
            await response.Content.ReadAsStringAsync();

        Assert.Contains(
            "BrowserRequestRejected",
            body);
    }

    [Theory]
    [InlineData("/api/auth/refresh", "refresh", 200)]
    [InlineData("/api/auth/refresh/", "refresh", 200)]
    [InlineData("/api/auth/refresh", "browser", 403)]
    [InlineData("/api/auth/refresh/", "browser", 403)]
    [InlineData("/API/AUTH/REFRESH", "refresh", 200)]
    [InlineData("/api/auth/test", "browser", 200)]
    [InlineData("/api/auth/test", "refresh", 403)]
    [InlineData("/api/auth/test", "invalid", 403)]
    [InlineData("/api/auth/test", null, 403)]
    public async Task AuthenticationMutation_WithoutOrigin_ValidatesHeader(
        string path,
        string? header,
        int expectedStatus)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Post,
            path,
            requestHeader: header);

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            expectedStatus,
            (int)response.StatusCode);
    }

    [Fact]
    public async Task SessionDeletion_WithoutHeader_IsRejected()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request = CreateRequest(
            HttpMethod.Delete,
            $"/api/auth/sessions/{Guid.NewGuid()}");

        using var response =
            await client.SendAsync(request);

        Assert.Equal(
            HttpStatusCode.Forbidden,
            response.StatusCode);
    }
}
