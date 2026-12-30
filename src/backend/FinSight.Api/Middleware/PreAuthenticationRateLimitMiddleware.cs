using FinSight.Api.Security;

namespace FinSight.Api.Middleware;

public sealed class PreAuthenticationRateLimitMiddleware(
    RequestDelegate next)
{
    public async Task InvokeAsync(
        HttpContext context,
        PreAuthenticationRateLimiter limiter)
    {
        using var lease = limiter.AttemptAcquire(context);

        if (!lease.IsAcquired)
        {
            await FinSightRateLimiting
                .WriteRejectedResponseAsync(
                    context,
                    lease,
                    context.RequestAborted);

            return;
        }

        await next(context);
    }
}
