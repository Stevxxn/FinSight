
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class DatabaseIsolationTests : IntegrationTestBase
{
    public DatabaseIsolationTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task ResetDatabase_ShouldRemoveDataAndPreserveMigrations()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        var account = TestDataFactory.CreateAccount(
            user.Id);

        var category = TestDataFactory.CreateCategory(
            user.Id);

        string[] migrationsBeforeReset;

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Accounts.Add(account);
            context.Categories.Add(category);

            await context.SaveChangesAsync();

            Assert.Equal(
                1,
                await context.Users.CountAsync());

            Assert.Equal(
                1,
                await context.Accounts.CountAsync());

            Assert.Equal(
                1,
                await context.Categories.CountAsync());

            migrationsBeforeReset =
                (await context.Database
                    .GetAppliedMigrationsAsync())
                    .ToArray();

            Assert.NotEmpty(migrationsBeforeReset);
        }

        // Act
        await Fixture.ResetDatabaseAsync();

        // Assert
        await using var readContext = CreateDbContext();

        Assert.Equal(
            "finsight_test",
            readContext.Database
                .GetDbConnection()
                .Database);

        Assert.Equal(
            0,
            await readContext.Users.CountAsync());

        Assert.Equal(
            0,
            await readContext.Accounts.CountAsync());

        Assert.Equal(
            0,
            await readContext.Categories.CountAsync());

        Assert.Equal(
            0,
            await readContext.Transactions.CountAsync());

        Assert.Equal(
            0,
            await readContext.Transfers.CountAsync());

        Assert.Equal(
            0,
            await readContext.Budgets.CountAsync());

        Assert.Equal(
            0,
            await readContext.Invoices.CountAsync());

        Assert.Equal(
            0,
            await readContext.InvoiceItems.CountAsync());

        var migrationsAfterReset =
            (await readContext.Database
                .GetAppliedMigrationsAsync())
                .ToArray();

        Assert.Equal(
            migrationsBeforeReset,
            migrationsAfterReset);

        Assert.Empty(
            await readContext.Database
                .GetPendingMigrationsAsync());
    }
}
