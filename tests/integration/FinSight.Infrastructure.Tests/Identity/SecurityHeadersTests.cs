using FinSight.Api.Middleware;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

public sealed class SecurityHeadersTests
{
    private static async Task<WebApplication> CreateApplicationAsync()
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = "Testing"
            });

        builder.WebHost.UseTestServer();

        var app = builder.Build();

        app.UseMiddleware<SecurityHeadersMiddleware>();

        app.MapGet(
            "/test/{status:int}",
            (int status) => Results.StatusCode(status));

        app.MapGet("/powered-by", (HttpContext context) =>
        {
            context.Response.Headers["X-Powered-By"] =
                "TestServer";

            return Results.Ok();
        });

        await app.StartAsync();

        return app;
    }

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    [InlineData(204)]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(403)]
    [InlineData(404)]
    [InlineData(409)]
    [InlineData(413)]
    [InlineData(429)]
    [InlineData(500)]
    public async Task Responses_IncludeSecurityHeaders(
        int status)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync($"/test/{status}");

        Assert.Equal(status, (int)response.StatusCode);

        Assert.Equal(
            "nosniff",
            Assert.Single(response.Headers.GetValues(
                "X-Content-Type-Options")));

        Assert.Equal(
            "DENY",
            Assert.Single(response.Headers.GetValues(
                "X-Frame-Options")));

        Assert.Equal(
            "no-referrer",
            Assert.Single(response.Headers.GetValues(
                "Referrer-Policy")));

        var csp = Assert.Single(
            response.Headers.GetValues(
                "Content-Security-Policy"));

        Assert.Equal(
            "default-src 'none'; " +
            "frame-ancestors 'none'; " +
            "base-uri 'none'; " +
            "form-action 'none'",
            csp);

        Assert.Equal(
            "camera=(), microphone=(), geolocation=()",
            Assert.Single(response.Headers.GetValues(
                "Permissions-Policy")));
    }

    [Fact]
    public async Task PoweredByHeader_IsRemoved()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync("/powered-by");

        Assert.False(
            response.Headers.Contains("X-Powered-By"));
    }

    [Fact]
    public async Task UnmatchedRoute_ReceivesSecurityHeaders()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync("/nonexistent");

        Assert.Equal(404, (int)response.StatusCode);

        Assert.True(
            response.Headers.Contains(
                "Content-Security-Policy"));

        Assert.True(
            response.Headers.Contains(
                "X-Content-Type-Options"));

        Assert.True(
            response.Headers.Contains(
                "X-Frame-Options"));
    }
}
