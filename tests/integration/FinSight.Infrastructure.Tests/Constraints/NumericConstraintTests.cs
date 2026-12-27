
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Constraints;

[Collection(PostgreSqlCollection.Name)]
public sealed class NumericConstraintTests : IntegrationTestBase
{
    private static readonly DateOnly TestDate =
        new(2026, 12, 26);

    public NumericConstraintTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<Dictionary<string, Guid>>
        CreateFinancialDataAsync()
    {
        var user = TestDataFactory.CreateUser();

        var sourceAccount = TestDataFactory.CreateAccount(
            user.Id,
            "Main Bank Account",
            AccountType.Bank,
            1000m);

        var targetAccount = TestDataFactory.CreateAccount(
            user.Id,
            "Savings Account",
            AccountType.Savings,
            500m);

        var category = TestDataFactory.CreateCategory(
            user.Id,
            "Groceries",
            CategoryType.Expense);

        var transaction = Transaction.Create(
            sourceAccount,
            category,
            TransactionType.Expense,
            50m,
            "Test expense",
            TestDate);

        var transfer = new Transfer(
            sourceAccount,
            targetAccount,
            100m,
            "Test transfer",
            TestDate);

        var budget = new Budget(
            category,
            300m,
            12,
            2026);

        var invoice = new Invoice(
            user.Id,
            "test-invoice.pdf",
            $"invoices/{Guid.NewGuid():N}.pdf",
            new string('a', 64));

        invoice.StartProcessing();

        invoice.SetInvoiceDetails(
            "Test Supplier",
            null,
            "001-001-000000001",
            null,
            TestDate);

        invoice.AddItem(
            "Test Product",
            2m,
            10m,
            1m,
            2m);

        invoice.MarkAsPendingReview();

        var invoiceItem = Assert.Single(invoice.Items);

        await using var context = CreateDbContext();

        context.Users.Add(user);

        context.Accounts.AddRange(
            sourceAccount,
            targetAccount);

        context.Categories.Add(category);
        context.Transactions.Add(transaction);
        context.Transfers.Add(transfer);
        context.Budgets.Add(budget);
        context.Invoices.Add(invoice);

        await context.SaveChangesAsync();

        return new Dictionary<string, Guid>
        {
            ["accounts"] = sourceAccount.Id,
            ["transactions"] = transaction.Id,
            ["transfers"] = transfer.Id,
            ["budgets"] = budget.Id,
            ["invoices"] = invoice.Id,
            ["invoice_items"] = invoiceItem.Id
        };
    }

    [Theory]
    [InlineData("accounts", "opening_balance")]
    [InlineData("transactions", "amount")]
    [InlineData("transfers", "amount")]
    [InlineData("budgets", "amount")]
    [InlineData("invoices", "subtotal")]
    [InlineData("invoices", "discount_total")]
    [InlineData("invoices", "tax_total")]
    [InlineData("invoices", "total")]
    [InlineData("invoice_items", "quantity")]
    [InlineData("invoice_items", "unit_price")]
    [InlineData("invoice_items", "discount")]
    [InlineData("invoice_items", "tax_amount")]
    [InlineData("invoice_items", "subtotal")]
    [InlineData("invoice_items", "total")]
    public async Task NumericColumn_ShouldRejectNaN(
        string table,
        string column)
    {
        // Arrange
        var records = await CreateFinancialDataAsync();

        var recordId = records[table];

        var expectedConstraint =
            $"ck_{table}_finite_amounts";

        await using var context = CreateDbContext();

        // Table and column identifiers are restricted
        // to the fixed test cases declared above.
        var sql = $"""
            UPDATE "{table}"
            SET "{column}" = 'NaN'::numeric
            WHERE id = @record_id;
            """;

        var parameter = new NpgsqlParameter(
            "record_id",
            recordId);

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => context.Database.ExecuteSqlRawAsync(
                    sql,
                    parameter));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        Assert.Equal(
            expectedConstraint,
            exception.ConstraintName);

        // Verify that the original value remains readable.
        await using var readContext = CreateDbContext();

        var verificationSql = $"""
            SELECT "{column}" AS "Value"
            FROM "{table}"
            WHERE id = @record_id
            """;

        var verificationParameter = new NpgsqlParameter(
            "record_id",
            recordId);

        var values = await readContext.Database
            .SqlQueryRaw<decimal>(
                verificationSql,
                verificationParameter)
            .ToListAsync();

        Assert.Single(values);
    }
}
