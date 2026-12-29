using FinSight.Application.Authentication.Interfaces;
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Tokens;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using FinSight.Infrastructure.Identity.Authorization;
namespace FinSight.Infrastructure.Identity.Configuration;

public static class JwtAuthenticationConfiguration
{
    public static IServiceCollection AddFinSightJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var signingKey =
            configuration["Jwt:SigningKeyBase64"];

        var settings = new JwtSettings(
            signingKey ?? string.Empty);

        services.AddSingleton(settings);

        services.TryAddSingleton<TimeProvider>(
            TimeProvider.System);

        services.AddSingleton<
            IAccessTokenGenerator,
            JwtAccessTokenGenerator>();

        services.AddScoped<JwtSessionValidator>();

        services.AddScoped<
            IAuthorizationHandler,
            VerifiedAdministratorHandler>();

        services
            .AddAuthentication(
                JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.MapInboundClaims = false;

                options.IncludeErrorDetails = false;

                options.SaveToken = false;

                options.TokenValidationParameters =
                    settings.CreateValidationParameters();

                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var validator = context.HttpContext
                            .RequestServices
                            .GetRequiredService<JwtSessionValidator>();

                        if (context.Principal is null ||
                            !await validator.ValidateAsync(
                                context.Principal,
                                context.HttpContext.RequestAborted))
                        {
                            context.Fail(
                                "Invalid authentication session.");
                        }
                    }
                };
            });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy =
                new AuthorizationPolicyBuilder(
                        JwtBearerDefaults.AuthenticationScheme)
                    .RequireAuthenticatedUser()
                    .Build();

            options.AddPolicy(
                AuthorizationPolicies.AuthenticatedUser,
                policy =>
                {
                    policy.AddAuthenticationSchemes(
                        JwtBearerDefaults.AuthenticationScheme);

                    policy.RequireAuthenticatedUser();

                    policy.RequireRole(
                        ApplicationRoles.User,
                        ApplicationRoles.Admin);
                });

            options.AddPolicy(
                AuthorizationPolicies.AdministratorOnly,
                policy =>
                {
                    policy.AddAuthenticationSchemes(
                        JwtBearerDefaults.AuthenticationScheme);

                    policy.RequireAuthenticatedUser();

                    policy.RequireRole(
                        ApplicationRoles.Admin);

                    policy.AddRequirements(
                        new VerifiedAdministratorRequirement());
                });
        });

        return services;
    }
}
