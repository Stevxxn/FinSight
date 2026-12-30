using System.Text.Json;
using FinSight.Api.Middleware;
using FinSight.Api.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

public sealed class GlobalExceptionTests
{
    private const string SensitiveMessage =
        "INTERNAL_SECRET_TEST_VALUE";

    private static async Task<WebApplication> CreateApplicationAsync(
        string environment = "Testing")
    {
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions
            {
                EnvironmentName = environment
            });

        builder.WebHost.UseTestServer();

        builder.Configuration[
            "BrowserSecurity:AllowedOrigins:0"] =
                "https://localhost:5173";

        builder.Services.AddFinSightCors(
            builder.Configuration);

        var app = builder.Build();

        app.UseMiddleware<SecurityHeadersMiddleware>();

        app.UseMiddleware<GlobalExceptionMiddleware>();

        app.UseRouting();

        app.UseCors(FinSightCors.PolicyName);

        app.MapGet("/success", () => Results.Ok());

        app.MapGet(
            "/error",
            (HttpContext _) =>
                Task.FromException(
                    new InvalidOperationException(
                        SensitiveMessage)));

        app.MapGet(
            "/bad-request/{status:int}",
            (int status) =>
                Task.FromException(
                    new BadHttpRequestException(
                        SensitiveMessage,
                        status)));

        await app.StartAsync();

        return app;
    }

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    [InlineData("Production")]
    public async Task UnexpectedException_ReturnsSanitizedResponse(
        string environment)
    {
        await using var app =
            await CreateApplicationAsync(environment);

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync("/error");

        Assert.Equal(500, (int)response.StatusCode);

        var body =
            await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(SensitiveMessage, body);

        Assert.DoesNotContain(
            "InvalidOperationException",
            body);

        using var document = JsonDocument.Parse(body);

        var root = document.RootElement;

        Assert.Equal(
            500,
            root.GetProperty("status").GetInt32());

        Assert.Equal(
            "InternalServerError",
            root.GetProperty("code").GetString());

        Assert.False(string.IsNullOrWhiteSpace(
            root.GetProperty("traceId").GetString()));
    }

    [Theory]
    [InlineData(400, "BadHttpRequest")]
    [InlineData(408, "BadHttpRequest")]
    [InlineData(413, "RequestBodyTooLarge")]
    [InlineData(414, "BadHttpRequest")]
    [InlineData(431, "BadHttpRequest")]
    public async Task BadHttpRequest_PreservesStatusCode(
        int status,
        string expectedCode)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync(
                $"/bad-request/{status}");

        Assert.Equal(status, (int)response.StatusCode);

        var body =
            await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(SensitiveMessage, body);

        using var document = JsonDocument.Parse(body);

        Assert.Equal(
            expectedCode,
            document.RootElement
                .GetProperty("code")
                .GetString());
    }

    [Fact]
    public async Task ErrorResponse_DisablesCaching()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync("/error");

        Assert.True(
            response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task ErrorResponse_PreservesSecurityHeaders()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync("/error");

        Assert.True(response.Headers.Contains(
            "X-Content-Type-Options"));

        Assert.True(response.Headers.Contains(
            "Content-Security-Policy"));

        Assert.True(response.Headers.Contains(
            "X-Frame-Options"));

        Assert.True(response.Headers.Contains(
            "Referrer-Policy"));

        Assert.True(response.Headers.Contains(
            "Permissions-Policy"));
    }

    [Fact]
    public async Task SuccessfulRequest_IsNotModified()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var response =
            await client.GetAsync("/success");

        Assert.Equal(200, (int)response.StatusCode);
    }

    [Fact]
    public async Task Server_RemainsAvailableAfterException()
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var failed =
            await client.GetAsync("/error");

        Assert.Equal(500, (int)failed.StatusCode);

        using var successful =
            await client.GetAsync("/success");

        Assert.Equal(200, (int)successful.StatusCode);
    }

    [Theory]
    [InlineData("https://localhost:5173", true)]
    [InlineData("https://untrusted.example", false)]
    [InlineData(null, false)]
    public async Task ErrorResponse_RespectsCorsPolicy(
        string? origin,
        bool expectedCorsHeaders)
    {
        await using var app =
            await CreateApplicationAsync();

        using var client = app.GetTestClient();

        using var request =
            new HttpRequestMessage(
                HttpMethod.Get,
                "/error");

        if (origin is not null)
        {
            request.Headers.Add("Origin", origin);
        }

        using var response =
            await client.SendAsync(request);

        Assert.Equal(500, (int)response.StatusCode);

        Assert.Equal(
            expectedCorsHeaders,
            response.Headers.Contains(
                "Access-Control-Allow-Origin"));

        Assert.Equal(
            expectedCorsHeaders,
            response.Headers.Contains(
                "Access-Control-Allow-Credentials"));

        if (expectedCorsHeaders)
        {
            Assert.Equal(
                origin,
                response.Headers.GetValues(
                    "Access-Control-Allow-Origin").Single());

            Assert.Equal(
                "true",
                response.Headers.GetValues(
                    "Access-Control-Allow-Credentials").Single());
        }

        var body =
            await response.Content.ReadAsStringAsync();

        Assert.DoesNotContain(SensitiveMessage, body);

        Assert.True(
            response.Headers.CacheControl?.NoStore);
    }
}
