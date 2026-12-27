
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class TransactionPersistenceTests : IntegrationTestBase
{
    private static readonly DateOnly TestDate =
        new(2026, 12, 26);

    public TransactionPersistenceTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<(Account Account, Category Income, Category Expense)>
        CreateFinancialDataAsync()
    {
        var user = TestDataFactory.CreateUser();

        var account = TestDataFactory.CreateAccount(
            user.Id,
            openingBalance: 1000m);

        var income = TestDataFactory.CreateCategory(
            user.Id,
            "Salary",
            CategoryType.Income);

        var expense = TestDataFactory.CreateCategory(
            user.Id,
            "Groceries",
            CategoryType.Expense);

        await using var context = CreateDbContext();

        context.Users.Add(user);
        context.Accounts.Add(account);
        context.Categories.AddRange(income, expense);

        await context.SaveChangesAsync();

        return (account, income, expense);
    }

    [Fact]
    public async Task Transaction_ShouldPersistIncome()
    {
        // Arrange
        var data = await CreateFinancialDataAsync();

        var transaction = Transaction.Create(
            data.Account,
            data.Income,
            TransactionType.Income,
            500.75m,
            "Monthly salary",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transactions.Add(transaction);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Transactions
            .AsNoTracking()
            .SingleAsync(item => item.Id == transaction.Id);

        // Assert
        Assert.Equal(data.Account.Id, persisted.AccountId);
        Assert.Equal(data.Income.Id, persisted.CategoryId);
        Assert.Equal(TransactionType.Income, persisted.Type);
        Assert.Equal(500.75m, persisted.Amount);
        Assert.Equal("Monthly salary", persisted.Description);
        Assert.Equal(TestDate, persisted.TransactionDate);
        Assert.Null(persisted.TransferId);
        Assert.Equal(500.75m, persisted.GetSignedAmount());
    }

    [Fact]
    public async Task Transaction_ShouldPersistExpense()
    {
        // Arrange
        var data = await CreateFinancialDataAsync();

        var transaction = Transaction.Create(
            data.Account,
            data.Expense,
            TransactionType.Expense,
            120.50m,
            "Weekly groceries",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transactions.Add(transaction);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Transactions
            .AsNoTracking()
            .SingleAsync(item => item.Id == transaction.Id);

        // Assert
        Assert.Equal(TransactionType.Expense, persisted.Type);
        Assert.Equal(data.Expense.Id, persisted.CategoryId);
        Assert.Equal(120.50m, persisted.Amount);
        Assert.Equal(-120.50m, persisted.GetSignedAmount());
        Assert.Null(persisted.TransferId);
    }

    [Fact]
    public async Task Transaction_ShouldCalculateAccountBalance()
    {
        // Arrange
        var data = await CreateFinancialDataAsync();

        var income = Transaction.Create(
            data.Account,
            data.Income,
            TransactionType.Income,
            500m,
            "Salary",
            TestDate);

        var expense = Transaction.Create(
            data.Account,
            data.Expense,
            TransactionType.Expense,
            120.50m,
            "Groceries",
            TestDate);

        var secondExpense = Transaction.Create(
            data.Account,
            data.Expense,
            TransactionType.Expense,
            30m,
            "Additional expense",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transactions.AddRange(
                income,
                expense,
                secondExpense);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var account = await readContext.Accounts
            .AsNoTracking()
            .SingleAsync(item => item.Id == data.Account.Id);

        var transactions = await readContext.Transactions
            .AsNoTracking()
            .Where(item => item.AccountId == account.Id)
            .ToListAsync();

        var balance = account.OpeningBalance +
            transactions.Sum(item => item.GetSignedAmount());

        // Assert
        Assert.Equal(3, transactions.Count);
        Assert.Equal(1349.50m, balance);
    }

    [Fact]
    public async Task Transaction_ShouldRejectZeroAmount()
    {
        // Arrange
        var data = await CreateFinancialDataAsync();

        var transaction = Transaction.Create(
            data.Account,
            data.Income,
            TransactionType.Income,
            100m,
            "Valid income",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transactions.Add(transaction);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        UPDATE transactions
                        SET amount = 0
                        WHERE id = {transaction.Id}
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        Assert.Equal(
            "ck_transactions_amount",
            exception.ConstraintName);

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Transactions
            .AsNoTracking()
            .SingleAsync(item => item.Id == transaction.Id);

        Assert.Equal(100m, persisted.Amount);
    }

    [Fact]
    public async Task Transaction_ShouldRejectNonexistentAccount()
    {
        // Arrange
        var data = await CreateFinancialDataAsync();

        var transaction = Transaction.Create(
            data.Account,
            data.Income,
            TransactionType.Income,
            100m,
            "Valid income",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transactions.Add(transaction);

            await context.SaveChangesAsync();
        }

        var nonexistentAccountId = Guid.NewGuid();

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        UPDATE transactions
                        SET account_id = {nonexistentAccountId}
                        WHERE id = {transaction.Id}
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.ForeignKeyViolation,
            exception.SqlState);

        Assert.Equal(
            "FK_transactions_accounts_account_id",
            exception.ConstraintName);
    }

    [Fact]
    public async Task Transaction_ShouldRejectMissingCategory()
    {
        // Arrange
        var data = await CreateFinancialDataAsync();

        var transaction = Transaction.Create(
            data.Account,
            data.Expense,
            TransactionType.Expense,
            50m,
            "Valid expense",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transactions.Add(transaction);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        UPDATE transactions
                        SET category_id = NULL
                        WHERE id = {transaction.Id}
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Transactions
            .AsNoTracking()
            .SingleAsync(item => item.Id == transaction.Id);

        Assert.Equal(data.Expense.Id, persisted.CategoryId);
    }
}
