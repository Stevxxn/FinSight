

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
    public async Task Database_ShouldApplyUniqueEmailMigration()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            "20261227222757_EnforceUniqueNormalizedEmail",
            appliedMigrations);
    }

    [Fact]
    public async Task Database_ShouldApplyAuthenticationSessionsMigration()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            appliedMigrations,
            migration => migration.EndsWith(
                "_AddAuthenticationSessionsAndRefreshTokens",
                StringComparison.Ordinal));
    }

    [Fact]
    public async Task Database_ShouldBeReachable()
    {
        await using var context = _fixture.CreateDbContext();

        var canConnect =
            await context.Database.CanConnectAsync();

        Assert.True(canConnect);
    }

    [Fact]
    public async Task Database_ShouldHaveInitialMigrationApplied()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            "20261227040155_InitialCreate",
            appliedMigrations);
    }

    [Fact]
    public async Task Database_ShouldHaveNoPendingMigrations()
    {
        await using var context = _fixture.CreateDbContext();

        var pendingMigrations =
            await context.Database.GetPendingMigrationsAsync();

        Assert.Empty(pendingMigrations);
    }

    [Fact]
    public async Task Database_ShouldHaveNoPendingModelChanges()
    {
        await using var context = _fixture.CreateDbContext();

        Assert.False(
            context.Database.HasPendingModelChanges());
    }

    [Fact]
    public async Task Database_ShouldContainAllExpectedTables()
    {
        await using var context = _fixture.CreateDbContext();

        string[] expectedTables =
        [
            "__EFMigrationsHistory",
            "accounts",
            "administrative_audit",
            "administrative_locks",
            "administrative_security_events",
            "auth_sessions",
            "budgets",
            "categories",
            "google_auth_challenges",
            "invoice_items",
            "invoices",
            "refresh_tokens",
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

        var actualTables = await context.Database
            .SqlQueryRaw<string>(
                """
                SELECT table_name AS "Value"
                FROM information_schema.tables
                WHERE table_schema = 'public'
                AND table_type = 'BASE TABLE'
                """)
            .ToListAsync();

        Assert.Equal(
            expectedTables.OrderBy(name => name),
            actualTables.OrderBy(name => name));
    }
    [Fact]
    public async Task Database_ShouldApplyGoogleAuthenticationMigration()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            "20261228061734_AddGoogleAuthenticationChallenges",
            appliedMigrations);
    }

    [Fact]
    public async Task Database_ShouldApplyAdministrativeSecurityMigration()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            "20261229022810_AddAdministrativeSecurity",
            appliedMigrations);
    }

    [Fact]
    public async Task Database_ShouldApplyAdministrativeSecurityEventsMigration()
    {
        await using var context = _fixture.CreateDbContext();

        var appliedMigrations =
            await context.Database.GetAppliedMigrationsAsync();

        Assert.Contains(
            "20261229052452_AddAdministrativeSecurityEvents",
            appliedMigrations);
    }
}
