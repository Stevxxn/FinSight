
using System.Security.Cryptography;
using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity.Configuration;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Helpers;

internal static class IdentityServiceFactory
{
    public static ServiceProvider Create(
        PostgreSqlFixture fixture)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        fixture.GetConnectionString(),

                    ["Jwt:SigningKeyBase64"] =
                        Convert.ToBase64String(
                            RandomNumberGenerator.GetBytes(32))
                })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddRouting();

        services.AddAuthentication();

        services.AddHttpContextAccessor();

        services.AddInfrastructure(configuration);

        services.AddFinSightJwtAuthentication(configuration);

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });
    }
}
