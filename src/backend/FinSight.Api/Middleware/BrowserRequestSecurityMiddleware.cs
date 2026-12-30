using FinSight.Api.Security;

namespace FinSight.Api.Middleware;

public sealed class BrowserRequestSecurityMiddleware(
    RequestDelegate next,
    BrowserSecuritySettings settings)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var request = context.Request;

        if (!request.Path.StartsWithSegments(
                "/api",
                StringComparison.OrdinalIgnoreCase)
            || HttpMethods.IsGet(request.Method)
            || HttpMethods.IsHead(request.Method)
            || HttpMethods.IsOptions(request.Method))
        {
            await next(context);
            return;
        }

        var hasOrigin = request.Headers.TryGetValue(
            "Origin",
            out var origins);

        var hasFetchMetadata = request.Headers.TryGetValue(
            "Sec-Fetch-Site",
            out var fetchSites);

        if (hasFetchMetadata
            && (fetchSites.Count != 1
                || fetchSites[0] == "cross-site"))
        {
            await RejectAsync(context);
            return;
        }

        if (hasOrigin)
        {
            if (origins.Count != 1
                || string.IsNullOrWhiteSpace(origins[0])
                || !settings.IsAllowedOrigin(origins[0]!))
            {
                await RejectAsync(context);
                return;
            }
        }

        var isAuthenticationMutation =
            request.Path.StartsWithSegments(
                "/api/auth",
                StringComparison.OrdinalIgnoreCase);

        if (isAuthenticationMutation
            || hasOrigin
            || hasFetchMetadata)
        {
            var expectedValue =
                string.Equals(
                    request.Path.Value?.TrimEnd('/'),
                    "/api/auth/refresh",
                    StringComparison.OrdinalIgnoreCase)
                    ? "refresh"
                    : "browser";

            if (!request.Headers.TryGetValue(
                    FinSightCors.RequestHeader,
                    out var header)
                || header.Count != 1
                || !string.Equals(
                    header[0],
                    expectedValue,
                    StringComparison.Ordinal))
            {
                await RejectAsync(context);
                return;
            }
        }

        await next(context);
    }

    private static async Task RejectAsync(
        HttpContext context)
    {
        context.Response.StatusCode =
            StatusCodes.Status403Forbidden;

        context.Response.Headers["Cache-Control"] =
            "no-store";

        await context.Response.WriteAsJsonAsync(
            new
            {
                code = "BrowserRequestRejected",
                message = "Browser request rejected."
            },
            cancellationToken:
                context.RequestAborted);
    }
}
