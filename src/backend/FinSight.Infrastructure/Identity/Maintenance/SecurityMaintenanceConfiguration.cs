using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinSight.Infrastructure.Identity.Maintenance;

public static class SecurityMaintenanceConfiguration
{
    public static IServiceCollection AddFinSightSecurityMaintenance(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var settings = configuration
            .GetSection(SecurityMaintenanceSettings.SectionName)
            .Get<SecurityMaintenanceSettings>()
            ?? new SecurityMaintenanceSettings();

        settings.Validate();

        services.TryAddSingleton<TimeProvider>(TimeProvider.System);
        services.AddSingleton(settings);
        services.AddScoped<SecurityMaintenanceService>();
        services.AddHostedService<SecurityMaintenanceWorker>();

        return services;
    }
}
