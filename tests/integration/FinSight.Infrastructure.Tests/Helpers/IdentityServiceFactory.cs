
using System.Security.Cryptography;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Identity.Google;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FinSight.Infrastructure.Tests.Helpers;

internal static class IdentityServiceFactory
{
    public static ServiceProvider Create(
        PostgreSqlFixture fixture,
        IGoogleTokenValidator? googleTokenValidator = null)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        fixture.GetConnectionString(),

                    ["Jwt:SigningKeyBase64"] =
                        Convert.ToBase64String(
                            RandomNumberGenerator.GetBytes(32)),

                    ["Google:ClientId"] =
                        "123456789-finsight-test.apps.googleusercontent.com"
                })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddRouting();

        services.AddAuthentication();

        services.AddHttpContextAccessor();

        services.AddInfrastructure(configuration);

        services.AddFinSightJwtAuthentication(configuration);

        services.AddFinSightGoogleAuthentication(configuration);

        if (googleTokenValidator is not null)
        {
            services.RemoveAll<IGoogleTokenValidator>();

            services.AddSingleton<IGoogleTokenValidator>(
                googleTokenValidator);
        }

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });
    }
}
