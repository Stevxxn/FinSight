
using FinSight.Infrastructure.Persistence;
using Xunit;

namespace FinSight.Infrastructure.Tests.Fixtures;

public abstract class IntegrationTestBase : IAsyncLifetime
{
    protected PostgreSqlFixture Fixture { get; }

    protected IntegrationTestBase(PostgreSqlFixture fixture)
    {
        Fixture = fixture;
    }

    protected FinSightDbContext CreateDbContext()
    {
        return Fixture.CreateDbContext();
    }

    public Task InitializeAsync()
    {
        return Fixture.ResetDatabaseAsync();
    }

    public Task DisposeAsync()
    {
        return Task.CompletedTask;
    }
}
