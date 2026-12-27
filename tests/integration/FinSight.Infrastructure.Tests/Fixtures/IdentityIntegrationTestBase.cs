
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Fixtures;

public abstract class IdentityIntegrationTestBase
    : IntegrationTestBase
{
    protected IdentityIntegrationTestBase(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    protected ServiceProvider CreateServiceProvider()
    {
        return IdentityServiceFactory.Create(Fixture);
    }

    protected static ApplicationUser CreateUser()
    {
        var id = Guid.NewGuid();

        var email = $"user-{id:N}@example.test";

        return new ApplicationUser
        {
            Id = id,
            UserName = email,
            Email = email
        };
    }
}
