
using System.Security.Cryptography;
using System.Text;
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class InvoicePersistenceTests : IntegrationTestBase
{
    private static readonly DateOnly TestDate =
        new(2026, 12, 26);

    private const string TestAccessKey =
        "1234567890123456789012345678901234567890123456789";

    public InvoicePersistenceTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<Guid> CreateUserAsync()
    {
        var user = TestDataFactory.CreateUser();

        await using var context = CreateDbContext();

        context.Users.Add(user);

        await context.SaveChangesAsync();

        return user.Id;
    }

    private static string CreateFileHash()
    {
        var bytes = Encoding.UTF8.GetBytes(
            Guid.NewGuid().ToString("N"));

        return Convert.ToHexString(
            SHA256.HashData(bytes))
            .ToLowerInvariant();
    }

    private static Invoice CreateInvoice(
        Guid userId,
        string? fileHash = null)
    {
        return new Invoice(
            userId,
            "test-invoice.pdf",
            $"invoices/{Guid.NewGuid():N}.pdf",
            fileHash ?? CreateFileHash());
    }

    private static Invoice CreateReviewedInvoice(
        Guid userId,
        string? accessKey = null)
    {
        var invoice = CreateInvoice(userId);

        invoice.StartProcessing();

        invoice.SetInvoiceDetails(
            "Test Supermarket",
            "1234567890001",
            "001-001-000000001",
            accessKey,
            TestDate);

        invoice.AddItem(
            "Product A",
            2m,
            10m,
            2m,
            2.70m);

        invoice.AddItem(
            "Product B",
            3m,
            5m,
            0m,
            2.25m);

        invoice.MarkAsPendingReview();

        return invoice;
    }

    [Fact]
    public async Task Invoice_ShouldPersistPendingUpload()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var invoice = CreateInvoice(userId);

        await using (var context = CreateDbContext())
        {
            context.Invoices.Add(invoice);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Invoices
            .AsNoTracking()
            .SingleAsync(item => item.Id == invoice.Id);

        // Assert
        Assert.Equal(userId, persisted.UserId);
        Assert.Equal(invoice.FileHash, persisted.FileHash);
        Assert.Equal(invoice.StorageKey, persisted.StorageKey);
        Assert.Equal(
            "test-invoice.pdf",
            persisted.OriginalFileName);

        Assert.Equal(
            InvoiceStatus.PendingProcessing,
            persisted.Status);

        Assert.Equal("USD", persisted.Currency);
        Assert.Null(persisted.TransactionId);
        Assert.Equal(0m, persisted.Total);
    }

    [Fact]
    public async Task Invoice_ShouldPersistDetailsAndItems()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var invoice = CreateReviewedInvoice(
            userId,
            TestAccessKey);

        await using (var context = CreateDbContext())
        {
            context.Invoices.Add(invoice);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Invoices
            .AsNoTracking()
            .Include(item => item.Items)
            .SingleAsync(item => item.Id == invoice.Id);

        // Assert
        Assert.Equal(
            "Test Supermarket",
            persisted.SupplierName);

        Assert.Equal(
            "1234567890001",
            persisted.SupplierTaxId);

        Assert.Equal(
            "001-001-000000001",
            persisted.InvoiceNumber);

        Assert.Equal(TestAccessKey, persisted.AccessKey);
        Assert.Equal(TestDate, persisted.IssueDate);

        Assert.Equal(
            InvoiceStatus.PendingReview,
            persisted.Status);

        Assert.Equal(2, persisted.Items.Count);

        var product = Assert.Single(
            persisted.Items,
            item => item.Description == "Product A");

        Assert.Equal(invoice.Id, product.InvoiceId);
        Assert.Equal(2m, product.Quantity);
        Assert.Equal(10m, product.UnitPrice);
        Assert.Equal(2m, product.Discount);
        Assert.Equal(2.70m, product.TaxAmount);
        Assert.Equal(18m, product.Subtotal);
        Assert.Equal(20.70m, product.Total);
    }

    [Fact]
    public async Task Invoice_ShouldPreserveMonetaryTotals()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var invoice = CreateReviewedInvoice(userId);

        await using (var context = CreateDbContext())
        {
            context.Invoices.Add(invoice);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Invoices
            .AsNoTracking()
            .Include(item => item.Items)
            .SingleAsync(item => item.Id == invoice.Id);

        // Assert
        Assert.Equal(33m, persisted.Subtotal);
        Assert.Equal(2m, persisted.DiscountTotal);
        Assert.Equal(4.95m, persisted.TaxTotal);
        Assert.Equal(37.95m, persisted.Total);

        Assert.Equal(
            persisted.Total,
            persisted.Items.Sum(item => item.Total));

        Assert.Equal(
            persisted.Subtotal,
            persisted.Items.Sum(item => item.Subtotal));

        Assert.Equal(
            persisted.TaxTotal,
            persisted.Items.Sum(item => item.TaxAmount));
    }

    [Fact]
    public async Task Invoice_ShouldRejectDuplicateFileHash()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var fileHash = CreateFileHash();

        var firstInvoice = CreateInvoice(
            userId,
            fileHash);

        var duplicateInvoice = CreateInvoice(
            userId,
            fileHash);

        await using (var context = CreateDbContext())
        {
            context.Invoices.Add(firstInvoice);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        writeContext.Invoices.Add(duplicateInvoice);

        // Act
        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => writeContext.SaveChangesAsync());

        // Assert
        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);

        await using var readContext = CreateDbContext();

        Assert.Equal(
            1,
            await readContext.Invoices.CountAsync());
    }

    [Fact]
    public async Task Invoice_ShouldAllowSameFileForDifferentUsers()
    {
        // Arrange
        var firstUserId = await CreateUserAsync();
        var secondUserId = await CreateUserAsync();

        var fileHash = CreateFileHash();

        var firstInvoice = CreateInvoice(
            firstUserId,
            fileHash);

        var secondInvoice = CreateInvoice(
            secondUserId,
            fileHash);

        await using (var context = CreateDbContext())
        {
            context.Invoices.AddRange(
                firstInvoice,
                secondInvoice);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var invoices = await readContext.Invoices
            .AsNoTracking()
            .Where(item => item.FileHash == fileHash)
            .ToListAsync();

        // Assert
        Assert.Equal(2, invoices.Count);

        Assert.Contains(
            invoices,
            item => item.UserId == firstUserId);

        Assert.Contains(
            invoices,
            item => item.UserId == secondUserId);
    }

    [Fact]
    public async Task Invoice_ShouldRejectDuplicateAccessKey()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var firstInvoice = CreateReviewedInvoice(
            userId,
            TestAccessKey);

        var duplicateInvoice = CreateReviewedInvoice(
            userId,
            TestAccessKey);

        await using (var context = CreateDbContext())
        {
            context.Invoices.Add(firstInvoice);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        writeContext.Invoices.Add(duplicateInvoice);

        // Act
        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => writeContext.SaveChangesAsync());

        // Assert
        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);

        await using var readContext = CreateDbContext();

        Assert.Equal(
            1,
            await readContext.Invoices.CountAsync());

        Assert.Equal(
            2,
            await readContext.InvoiceItems.CountAsync());
    }

    [Fact]
    public async Task Invoice_ShouldPersistConfirmedTransaction()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var account = TestDataFactory.CreateAccount(
            userId);

        var category = TestDataFactory.CreateCategory(
            userId,
            "Groceries",
            CategoryType.Expense);

        var invoice = CreateReviewedInvoice(userId);

        var transaction = Transaction.Create(
            account,
            category,
            TransactionType.Expense,
            invoice.Total,
            "Supermarket invoice",
            TestDate);

        invoice.Confirm(transaction, account);

        await using (var context = CreateDbContext())
        {
            context.Accounts.Add(account);
            context.Categories.Add(category);
            context.Transactions.Add(transaction);
            context.Invoices.Add(invoice);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedInvoice = await readContext.Invoices
            .AsNoTracking()
            .Include(item => item.Items)
            .SingleAsync(item => item.Id == invoice.Id);

        var persistedTransaction =
            await readContext.Transactions
                .AsNoTracking()
                .SingleAsync(
                    item => item.Id == transaction.Id);

        // Assert
        Assert.Equal(
            InvoiceStatus.Confirmed,
            persistedInvoice.Status);

        Assert.Equal(
            transaction.Id,
            persistedInvoice.TransactionId);

        Assert.Equal(
            TransactionType.Expense,
            persistedTransaction.Type);

        Assert.Equal(
            persistedInvoice.Total,
            persistedTransaction.Amount);

        Assert.Equal(
            -37.95m,
            persistedTransaction.GetSignedAmount());

        Assert.Equal(2, persistedInvoice.Items.Count);
    }

    [Fact]
    public async Task Invoice_ShouldCascadeDeleteItems()
    {
        // Arrange
        var userId = await CreateUserAsync();

        var invoice = CreateReviewedInvoice(userId);

        await using (var context = CreateDbContext())
        {
            context.Invoices.Add(invoice);

            await context.SaveChangesAsync();
        }

        // Act
        await using (var deleteContext = CreateDbContext())
        {
            var affectedRows =
                await deleteContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        DELETE FROM invoices
                        WHERE id = {invoice.Id}
                        """);

            Assert.Equal(1, affectedRows);
        }

        // Assert
        await using var readContext = CreateDbContext();

        Assert.Equal(
            0,
            await readContext.Invoices.CountAsync());

        Assert.Equal(
            0,
            await readContext.InvoiceItems.CountAsync());

        Assert.Equal(
            1,
            await readContext.Users.CountAsync());
    }
}
