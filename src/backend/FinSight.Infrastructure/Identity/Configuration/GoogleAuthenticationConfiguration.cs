using FinSight.Infrastructure.Identity.Google;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Identity.Configuration;

public static class GoogleAuthenticationConfiguration
{
    public static IServiceCollection
        AddFinSightGoogleAuthentication(
            this IServiceCollection services,
            IConfiguration configuration)
    {
        var clientId = configuration["Google:ClientId"];

        var settings = new GoogleSettings(
            clientId ?? string.Empty);

        services.AddSingleton(settings);

        services.AddSingleton<
            IGoogleTokenValidator,
            GoogleTokenValidator>();

        services.AddScoped<GoogleChallengeService>();

        services.AddScoped<GoogleAuthenticationService>();

        return services;
    }
}
