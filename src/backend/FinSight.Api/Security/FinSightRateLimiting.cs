using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace FinSight.Api.Security;

public sealed class FinSightRateLimitSettings
{
    public int PreAuthentication { get; init; } = 240;

    public int General { get; init; } = 120;

    public int Register { get; init; } = 5;

    public int Login { get; init; } = 10;

    public int GoogleChallenge { get; init; } = 10;

    public int GoogleLogin { get; init; } = 10;

    public int Refresh { get; init; } = 20;

    public int ChangePassword { get; init; } = 5;

    public int AdministrativeRead { get; init; } = 60;

    public int AdministrativeWrite { get; init; } = 10;

    public void Validate()
    {
        int[] limits =
        [
            PreAuthentication,
            General,
            Register,
            Login,
            GoogleChallenge,
            GoogleLogin,
            Refresh,
            ChangePassword,
            AdministrativeRead,
            AdministrativeWrite
        ];

        if (limits.Any(limit => limit is < 1 or > 100_000))
        {
            throw new InvalidOperationException(
                "Rate limits must be between 1 and 100000.");
        }
    }
}

public static class FinSightRateLimiting
{
    public static IServiceCollection AddFinSightRateLimiting(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection("RateLimiting")
            .Get<FinSightRateLimitSettings>()
            ?? new FinSightRateLimitSettings();

        settings.Validate();

        services.AddSingleton(settings);

        services.AddSingleton<PreAuthenticationRateLimiter>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode =
                StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter =
                PartitionedRateLimiter.Create<HttpContext, string>(
                    context =>
                    {
                        if (!context.Request.Path.StartsWithSegments(
                                "/api",
                                StringComparison.OrdinalIgnoreCase))
                        {
                            return RateLimitPartition.GetNoLimiter(
                                "non-api");
                        }

                        return CreatePartition(
                            GetUserOrIpKey(context),
                            settings.General,
                            TimeSpan.FromMinutes(1));
                    });

            options.OnRejected = (context, cancellationToken) =>
                new ValueTask(
                    WriteRejectedResponseAsync(
                        context.HttpContext,
                        context.Lease,
                        cancellationToken));

            options.AddPolicy(
                RateLimitPolicies.Register,
                context => CreatePartition(
                    GetIpKey(context),
                    settings.Register,
                    TimeSpan.FromMinutes(15)));

            options.AddPolicy(
                RateLimitPolicies.Login,
                context => CreatePartition(
                    GetIpKey(context),
                    settings.Login,
                    TimeSpan.FromMinutes(1)));

            options.AddPolicy(
                RateLimitPolicies.GoogleChallenge,
                context => CreatePartition(
                    GetIpKey(context),
                    settings.GoogleChallenge,
                    TimeSpan.FromMinutes(1)));

            options.AddPolicy(
                RateLimitPolicies.GoogleLogin,
                context => CreatePartition(
                    GetIpKey(context),
                    settings.GoogleLogin,
                    TimeSpan.FromMinutes(1)));

            options.AddPolicy(
                RateLimitPolicies.Refresh,
                context => CreatePartition(
                    GetIpKey(context),
                    settings.Refresh,
                    TimeSpan.FromMinutes(1)));

            options.AddPolicy(
                RateLimitPolicies.ChangePassword,
                context => CreatePartition(
                    GetUserOrIpKey(context),
                    settings.ChangePassword,
                    TimeSpan.FromMinutes(1)));

            options.AddPolicy(
                RateLimitPolicies.AdministrativeRead,
                context => CreatePartition(
                    GetUserOrIpKey(context),
                    settings.AdministrativeRead,
                    TimeSpan.FromMinutes(1)));

            options.AddPolicy(
                RateLimitPolicies.AdministrativeWrite,
                context => CreatePartition(
                    GetUserOrIpKey(context),
                    settings.AdministrativeWrite,
                    TimeSpan.FromMinutes(1)));
        });

        return services;
    }

    internal static RateLimitPartition<string> CreatePartition(
        string key,
        int permitLimit,
        TimeSpan window)
    {
        return RateLimitPartition.GetFixedWindowLimiter(
            key,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = permitLimit,
                Window = window,
                AutoReplenishment = true,
                QueueLimit = 0,
                QueueProcessingOrder =
                    QueueProcessingOrder.OldestFirst
            });
    }

    internal static string GetIpKey(HttpContext context)
    {
        var address = context.Connection.RemoteIpAddress;

        if (address is null)
        {
            return "ip:unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            address = address.MapToIPv4();
        }

        if (address.AddressFamily ==
            System.Net.Sockets.AddressFamily.InterNetworkV6)
        {
            var bytes = address.GetAddressBytes();

            Array.Clear(bytes, 8, 8);

            address = new IPAddress(bytes);
        }

        return $"ip:{address}";
    }

    internal static string GetUserOrIpKey(
        HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var subjects = context.User
                .FindAll("sub")
                .ToArray();

            if (subjects.Length == 1
                && Guid.TryParse(
                    subjects[0].Value,
                    out var userId)
                && userId != Guid.Empty)
            {
                return $"user:{userId:N}";
            }
        }

        return GetIpKey(context);
    }

    internal static async Task WriteRejectedResponseAsync(
        HttpContext context,
        RateLimitLease lease,
        CancellationToken cancellationToken)
    {
        context.Response.StatusCode =
            StatusCodes.Status429TooManyRequests;

        context.Response.Headers["Cache-Control"] =
            "no-store";

        if (lease.TryGetMetadata(
                MetadataName.RetryAfter,
                out var retryAfter))
        {
            var seconds = Math.Max(
                1,
                Math.Ceiling(retryAfter.TotalSeconds));

            context.Response.Headers["Retry-After"] =
                seconds.ToString(
                    CultureInfo.InvariantCulture);
        }

        await context.Response.WriteAsJsonAsync(
            new
            {
                code = "RateLimitExceeded",
                message =
                    "Too many requests. Please try again later."
            },
            cancellationToken: cancellationToken);
    }
}

public sealed class PreAuthenticationRateLimiter : IDisposable
{
    private readonly PartitionedRateLimiter<HttpContext> _limiter;

    public PreAuthenticationRateLimiter(
        FinSightRateLimitSettings settings)
    {
        _limiter =
            PartitionedRateLimiter.Create<HttpContext, string>(
                context => FinSightRateLimiting.CreatePartition(
                    FinSightRateLimiting.GetIpKey(context),
                    settings.PreAuthentication,
                    TimeSpan.FromMinutes(1)));
    }

    public RateLimitLease AttemptAcquire(
        HttpContext context)
    {
        return _limiter.AttemptAcquire(
            context,
            permitCount: 1);
    }

    public void Dispose()
    {
        _limiter.Dispose();
    }
}
