
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class TransferPersistenceTests : IntegrationTestBase
{
    private static readonly DateOnly TestDate =
        new(2026, 12, 26);

    public TransferPersistenceTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<(Account Source, Account Target)>
        CreateAccountsAsync()
    {
        var user = TestDataFactory.CreateUser();

        var source = TestDataFactory.CreateAccount(
            user.Id,
            "Bank Account",
            AccountType.Bank,
            1000m);

        var target = TestDataFactory.CreateAccount(
            user.Id,
            "Savings Account",
            AccountType.Savings,
            500m);

        await using var context = CreateDbContext();

        context.Users.Add(user);
        context.Accounts.AddRange(source, target);

        await context.SaveChangesAsync();

        return (source, target);
    }

    [Fact]
    public async Task Transfer_ShouldPersistWithTwoMovements()
    {
        // Arrange
        var accounts = await CreateAccountsAsync();

        var transfer = new Transfer(
            accounts.Source,
            accounts.Target,
            200m,
            "Monthly savings",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transfers.Add(transfer);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Transfers
            .AsNoTracking()
            .Include(item => item.Transactions)
            .SingleAsync(item => item.Id == transfer.Id);

        // Assert
        Assert.Equal(accounts.Source.Id, persisted.SourceAccountId);
        Assert.Equal(accounts.Target.Id, persisted.TargetAccountId);
        Assert.Equal(200m, persisted.Amount);
        Assert.Equal(TestDate, persisted.TransferDate);
        Assert.Equal("Monthly savings", persisted.Description);
        Assert.Equal(2, persisted.Transactions.Count);

        var outgoing = Assert.Single(
            persisted.Transactions,
            item => item.Type == TransactionType.TransferOut);

        var incoming = Assert.Single(
            persisted.Transactions,
            item => item.Type == TransactionType.TransferIn);

        Assert.Equal(accounts.Source.Id, outgoing.AccountId);
        Assert.Equal(accounts.Target.Id, incoming.AccountId);
        Assert.Equal(200m, outgoing.Amount);
        Assert.Equal(200m, incoming.Amount);
        Assert.Equal(transfer.Id, outgoing.TransferId);
        Assert.Equal(transfer.Id, incoming.TransferId);
        Assert.Null(outgoing.CategoryId);
        Assert.Null(incoming.CategoryId);
        Assert.Equal(TestDate, outgoing.TransactionDate);
        Assert.Equal(TestDate, incoming.TransactionDate);
    }

    [Fact]
    public async Task Transfer_ShouldPreserveCombinedBalance()
    {
        // Arrange
        var accounts = await CreateAccountsAsync();

        var transfer = new Transfer(
            accounts.Source,
            accounts.Target,
            200m,
            "Savings transfer",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transfers.Add(transfer);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var movements = await readContext.Transactions
            .AsNoTracking()
            .Where(item => item.TransferId == transfer.Id)
            .ToListAsync();

        var sourceBalance = accounts.Source.OpeningBalance +
            movements
                .Where(item => item.AccountId == accounts.Source.Id)
                .Sum(item => item.GetSignedAmount());

        var targetBalance = accounts.Target.OpeningBalance +
            movements
                .Where(item => item.AccountId == accounts.Target.Id)
                .Sum(item => item.GetSignedAmount());

        // Assert
        Assert.Equal(800m, sourceBalance);
        Assert.Equal(700m, targetBalance);
        Assert.Equal(1500m, sourceBalance + targetBalance);
        Assert.Equal(0m, movements.Sum(item => item.GetSignedAmount()));
    }

    [Fact]
    public async Task Transfer_ShouldBeExcludedFromIncomeAndExpenses()
    {
        // Arrange
        var accounts = await CreateAccountsAsync();

        var transfer = new Transfer(
            accounts.Source,
            accounts.Target,
            150m,
            "Internal transfer",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transfers.Add(transfer);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var income = await readContext.Transactions
            .Where(item => item.Type == TransactionType.Income)
            .SumAsync(item => item.Amount);

        var expenses = await readContext.Transactions
            .Where(item => item.Type == TransactionType.Expense)
            .SumAsync(item => item.Amount);

        var movementCount =
            await readContext.Transactions.CountAsync();

        // Assert
        Assert.Equal(0m, income);
        Assert.Equal(0m, expenses);
        Assert.Equal(2, movementCount);
    }

    [Fact]
    public async Task Transfer_ShouldRejectSameSourceAndTarget()
    {
        // Arrange
        var accounts = await CreateAccountsAsync();

        var transfer = new Transfer(
            accounts.Source,
            accounts.Target,
            100m,
            "Valid transfer",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transfers.Add(transfer);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        UPDATE transfers
                        SET target_account_id = source_account_id
                        WHERE id = {transfer.Id}
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        await using var readContext = CreateDbContext();

        var persisted = await readContext.Transfers
            .AsNoTracking()
            .SingleAsync(item => item.Id == transfer.Id);

        Assert.Equal(accounts.Target.Id, persisted.TargetAccountId);
    }

    [Fact]
    public async Task Transfer_ShouldRejectDuplicateMovementType()
    {
        // Arrange
        var accounts = await CreateAccountsAsync();

        var transfer = new Transfer(
            accounts.Source,
            accounts.Target,
            100m,
            "Valid transfer",
            TestDate);

        await using (var context = CreateDbContext())
        {
            context.Transfers.Add(transfer);

            await context.SaveChangesAsync();
        }

        var duplicateId = Guid.NewGuid();

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        INSERT INTO transactions
                        (
                            id,
                            account_id,
                            category_id,
                            transfer_id,
                            type,
                            amount,
                            description,
                            transaction_date,
                            created_at_utc
                        )
                        VALUES
                        (
                            {duplicateId},
                            {accounts.Source.Id},
                            NULL,
                            {transfer.Id},
                            {(int)TransactionType.TransferOut},
                            {100m},
                            'Duplicate movement',
                            {TestDate},
                            {DateTime.UtcNow}
                        )
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            exception.SqlState);

        Assert.Equal(
            "ux_transactions_transfer_id_type",
            exception.ConstraintName);

        await using var readContext = CreateDbContext();

        Assert.Equal(
            2,
            await readContext.Transactions.CountAsync(
                item => item.TransferId == transfer.Id));
    }

    [Fact]
    public async Task Transfer_ShouldRollbackWhenOperationFails()
    {
        // Arrange
        var accounts = await CreateAccountsAsync();

        var transfer = new Transfer(
            accounts.Source,
            accounts.Target,
            200m,
            "Transfer to rollback",
            TestDate);

        await using (var context = CreateDbContext())
        {
            await using var databaseTransaction =
                await context.Database.BeginTransactionAsync();

            context.Transfers.Add(transfer);

            await context.SaveChangesAsync();

            Assert.Equal(
                1,
                await context.Transfers.CountAsync());

            Assert.Equal(
                2,
                await context.Transactions.CountAsync());

            // Act: force a database constraint violation.
            var exception =
                await Assert.ThrowsAsync<PostgresException>(
                    () => context.Database
                        .ExecuteSqlInterpolatedAsync(
                            $"""
                            UPDATE transfers
                            SET amount = 0
                            WHERE id = {transfer.Id}
                            """));

            Assert.Equal(
                PostgresErrorCodes.CheckViolation,
                exception.SqlState);

            await databaseTransaction.RollbackAsync();
        }

        // Assert using an independent context.
        await using var readContext = CreateDbContext();

        Assert.Equal(
            0,
            await readContext.Transfers.CountAsync());

        Assert.Equal(
            0,
            await readContext.Transactions.CountAsync());

        Assert.Equal(
            2,
            await readContext.Accounts.CountAsync());
    }
}
