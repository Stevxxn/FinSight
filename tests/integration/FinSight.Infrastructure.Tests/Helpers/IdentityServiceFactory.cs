
using FinSight.Infrastructure;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Helpers;

internal static class IdentityServiceFactory
{
    public static ServiceProvider Create(
        PostgreSqlFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:DefaultConnection"] =
                        fixture.GetConnectionString()
                })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();

        services.AddAuthentication();
        services.AddHttpContextAccessor();

        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });
    }
}
