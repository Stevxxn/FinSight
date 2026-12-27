
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class AccountPersistenceTests : IntegrationTestBase
{
    public AccountPersistenceTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task Account_ShouldBePersistedAndRetrieved()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        var account = TestDataFactory.CreateAccount(
            user.Id,
            "Main Bank Account",
            AccountType.Bank,
            1500.75m);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Accounts.Add(account);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedAccount = await readContext.Accounts
            .AsNoTracking()
            .SingleAsync(item => item.Id == account.Id);

        // Assert
        Assert.Equal(account.Id, persistedAccount.Id);
        Assert.Equal(user.Id, persistedAccount.UserId);
        Assert.Equal("Main Bank Account", persistedAccount.Name);
        Assert.Equal(AccountType.Bank, persistedAccount.Type);
        Assert.Equal(1500.75m, persistedAccount.OpeningBalance);
        Assert.Equal("USD", persistedAccount.Currency);
        Assert.True(persistedAccount.IsActive);
    }

    [Fact]
    public async Task Account_ShouldPreserveNegativeOpeningBalance()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        var account = TestDataFactory.CreateAccount(
            user.Id,
            "Negative Balance Account",
            AccountType.Bank,
            -250.35m);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Accounts.Add(account);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedAccount = await readContext.Accounts
            .AsNoTracking()
            .SingleAsync(item => item.Id == account.Id);

        // Assert
        Assert.Equal(
            -250.35m,
            persistedAccount.OpeningBalance);
    }

    [Fact]
    public async Task Account_ShouldPersistUpdates()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();
        var account = TestDataFactory.CreateAccount(user.Id);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Accounts.Add(account);

            await context.SaveChangesAsync();
        }

        // Act
        await using (var updateContext = CreateDbContext())
        {
            var storedAccount = await updateContext.Accounts
                .SingleAsync(item => item.Id == account.Id);

            storedAccount.Rename("Updated Account");
            storedAccount.Deactivate();

            await updateContext.SaveChangesAsync();
        }

        // Assert
        await using var readContext = CreateDbContext();

        var persistedAccount = await readContext.Accounts
            .AsNoTracking()
            .SingleAsync(item => item.Id == account.Id);

        Assert.Equal("Updated Account", persistedAccount.Name);
        Assert.False(persistedAccount.IsActive);
        Assert.NotNull(persistedAccount.UpdatedAtUtc);
    }

    [Fact]
    public async Task Account_ShouldRejectNonexistentUser()
    {
        // Arrange
        var account = TestDataFactory.CreateAccount(
            Guid.NewGuid());

        await using var context = CreateDbContext();

        context.Accounts.Add(account);

        // Act
        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => context.SaveChangesAsync());

        // Assert
        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.ForeignKeyViolation,
            postgresException.SqlState);

        Assert.Equal(
            "FK_accounts_users_user_id",
            postgresException.ConstraintName);
    }

    [Fact]
    public async Task Account_ShouldRejectUnsupportedCurrency()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();
        var account = TestDataFactory.CreateAccount(user.Id);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Accounts.Add(account);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        UPDATE accounts
                        SET currency = 'EUR'
                        WHERE id = {account.Id}
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        Assert.Equal(
            "ck_accounts_currency",
            exception.ConstraintName);

        await using var readContext = CreateDbContext();

        var persistedAccount = await readContext.Accounts
            .AsNoTracking()
            .SingleAsync(item => item.Id == account.Id);

        Assert.Equal("USD", persistedAccount.Currency);
    }
}
