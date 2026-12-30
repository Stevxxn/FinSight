namespace FinSight.Api.Security;

public sealed class BrowserSecuritySettings
{
    public string[] AllowedOrigins { get; init; } = [];

    public void Validate()
    {
        foreach (var origin in AllowedOrigins)
        {
            if (!Uri.TryCreate(
                    origin,
                    UriKind.Absolute,
                    out var uri)
                || uri.Scheme != Uri.UriSchemeHttps
                || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.Equals(
                    origin,
                    uri.GetLeftPart(UriPartial.Authority),
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Allowed browser origins must be valid HTTPS origins.");
            }
        }
    }

    public bool IsAllowedOrigin(string origin)
    {
        return AllowedOrigins.Contains(
            origin,
            StringComparer.Ordinal);
    }
}

public static class FinSightCors
{
    public const string PolicyName = "FinSightBrowser";

    public const string RequestHeader =
        "X-FinSight-Request";

    public static IServiceCollection AddFinSightCors(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection("BrowserSecurity")
            .Get<BrowserSecuritySettings>()
            ?? new BrowserSecuritySettings();

        settings.Validate();

        services.AddSingleton(settings);

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                policy
                    .WithOrigins(settings.AllowedOrigins)
                    .WithMethods(
                        "GET",
                        "POST",
                        "PUT",
                        "PATCH",
                        "DELETE",
                        "OPTIONS")
                    .WithHeaders(
                        "Authorization",
                        "Content-Type",
                        RequestHeader)
                    .WithExposedHeaders("Retry-After")
                    .AllowCredentials()
                    .SetPreflightMaxAge(
                        TimeSpan.FromMinutes(10));
            });
        });

        return services;
    }
}
