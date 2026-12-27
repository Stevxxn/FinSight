
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class MigrationTests
{
    private readonly PostgreSqlFixture _fixture;

    public MigrationTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Database_ShouldApplyNumericHardeningMigration()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            "20261227050221_HardenNumericConstraints",
            appliedMigrations);
    }

    [Fact]
    public async Task Database_ShouldBeReachable()
    {
        // Arrange
        await using var context = _fixture.CreateDbContext();

        // Act
        var canConnect =
            await context.Database.CanConnectAsync();

        // Assert
        Assert.True(canConnect);
    }

    [Fact]
    public async Task Database_ShouldHaveInitialMigrationApplied()
    {
        // Arrange
        await using var context = _fixture.CreateDbContext();

        // Act
        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        // Assert
        Assert.Contains(
            "20261227040155_InitialCreate",
            appliedMigrations);
    }

    [Fact]
    public async Task Database_ShouldHaveNoPendingMigrations()
    {
        // Arrange
        await using var context = _fixture.CreateDbContext();

        // Act
        var pendingMigrations =
            await context.Database.GetPendingMigrationsAsync();

        // Assert
        Assert.Empty(pendingMigrations);
    }

    [Fact]
    public async Task Database_ShouldContainAllExpectedTables()
    {
        // Arrange
        await using var context = _fixture.CreateDbContext();

        string[] expectedTables =
        [
            "__EFMigrationsHistory",
            "accounts",
            "budgets",
            "categories",
            "invoice_items",
            "invoices",
            "role_claims",
            "roles",
            "transactions",
            "transfers",
            "user_claims",
            "user_logins",
            "user_roles",
            "user_tokens",
            "users"
        ];

        // Act
        var actualTables = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT table_name AS "Value"
                FROM information_schema.tables
                WHERE table_schema = 'public'
                AND table_type = 'BASE TABLE'
                """)
            .ToListAsync();

        // Assert
        Assert.Equal(
            expectedTables.OrderBy(name => name),
            actualTables.OrderBy(name => name));
    }
}
