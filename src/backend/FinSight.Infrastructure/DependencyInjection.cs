
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Identity.Validators;
using FinSight.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Services;
using FinSight.Infrastructure.Identity.Administration;
using FinSight.Application.Administration.Interfaces;
namespace FinSight.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "The database connection string is not configured.");
        }

        services.AddDbContext<FinSightDbContext>(options =>
        {
            options.UseNpgsql(connectionString);
        });

        services.AddDataProtection();

        services
            .AddIdentityCore<ApplicationUser>(
                IdentityConfiguration.Configure)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<FinSightDbContext>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddPasswordValidator<FinSightPasswordValidator>();

        services.Configure<PasswordHasherOptions>(options =>
        {
            options.CompatibilityMode =
                PasswordHasherCompatibilityMode.IdentityV3;

            options.IterationCount = 210_000;
        });

        services.AddScoped<IdentityInitializer>();

        services.AddSingleton<RefreshTokenGenerator>();

        services.AddScoped<AuthenticationSessionService>();

        services.AddScoped<UserLockService>();

        services.AddScoped<AdministrativeLockService>();

        services.AddScoped<AdministratorProvisioningService>();

        services.AddScoped<
            IAdministrativeUserService,
            AdministrativeUserService>();

        services.AddScoped<SessionLockService>();

        services.AddScoped<SessionRevocationService>();

        services.AddScoped<
            IRefreshTokenService,
            RefreshTokenService>();

        services.AddScoped<
            ISessionManagementService,
            SessionManagementService>();

        services.AddScoped<
            IAuthenticationService,
            AuthenticationService>();

        services.AddScoped<
            IPasswordChangeService,
            PasswordChangeService>();

        return services;
    }
}
