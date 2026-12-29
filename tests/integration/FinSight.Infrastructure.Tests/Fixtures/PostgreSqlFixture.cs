
using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private const string DatabaseName = "finsight_test";

    private const string PostgreSqlImage =
        "postgres:18.7@sha256:6ffe8a1f493d046f17c6ba72238347d9b9c63bf90d1dd385ecee394942eaf8bc";

    private readonly PostgreSqlContainer _container =
        new PostgreSqlBuilder(PostgreSqlImage)
            .WithDatabase(DatabaseName)
            .WithUsername("finsight_test")
            .WithPassword(Guid.NewGuid().ToString("N"))
            .WithEnvironment("TZ", "UTC")
            .WithCleanUp(true)
            .Build();

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        await using var context = CreateDbContext();

        await context.Database.MigrateAsync();
    }

    public FinSightDbContext CreateDbContext()
    {
        var options =
            new DbContextOptionsBuilder<FinSightDbContext>()
                .UseNpgsql(_container.GetConnectionString())
                .Options;

        return new FinSightDbContext(options);
    }

    public async Task ResetDatabaseAsync()
    {
        await using var context = CreateDbContext();

        var actualDatabase = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT current_database() AS "Value"
                """)
            .SingleAsync();

        if (actualDatabase != DatabaseName)
        {
            throw new InvalidOperationException(
                "Database reset is only allowed in the test database.");
        }

        await context.Database.ExecuteSqlRawAsync(
            """
            TRUNCATE TABLE
                administrative_security_events,
                administrative_audit,
                administrative_locks,
                refresh_tokens,
                auth_sessions,
                invoice_items,
                invoices,
                transactions,
                transfers,
                budgets,
                categories,
                accounts,
                user_tokens,
                user_logins,
                user_claims,
                user_roles,
                role_claims,
                roles,
                google_auth_challenges,
                users
            RESTART IDENTITY;
            """);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    public string GetConnectionString()
    {
        return _container.GetConnectionString();
    }
}
