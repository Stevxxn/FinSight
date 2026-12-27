
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class InvoiceTests
{
    private readonly Guid _userId = Guid.NewGuid();

    private readonly DateOnly _date = new(2027, 1, 15);

    private Invoice CreateInvoice()
    {
        return new Invoice(
            _userId,
            "invoice.xml",
            "invoices/test.xml",
            new string('a', 64));
    }

    private Invoice CreateProcessingInvoice()
    {
        var invoice = CreateInvoice();
        invoice.StartProcessing();

        return invoice;
    }

    private Invoice CreateReviewInvoice()
    {
        var invoice = CreateProcessingInvoice();

        invoice.SetInvoiceDetails(
            "Test Supplier",
            null,
            "001-001-000000001",
            null,
            _date);

        invoice.AddItem("Product", 2m, 10m);

        invoice.MarkAsPendingReview();

        return invoice;
    }

    private Account CreateAccount()
    {
        return new Account(
            _userId, "Bank", AccountType.Bank, 100m);
    }

    private Transaction CreateExpense(
        Account account,
        decimal amount = 20m)
    {
        var category = new Category(
            account.UserId, "Food", CategoryType.Expense);

        return Transaction.Create(
            account, category, TransactionType.Expense,
            amount, "Invoice expense", _date);
    }

    [Fact]
    public void Constructor_ValidData_CreatesInvoice()
    {
        var invoice = CreateInvoice();

        Assert.NotEqual(Guid.Empty, invoice.Id);
        Assert.Equal(_userId, invoice.UserId);
        Assert.Equal("invoice.xml", invoice.OriginalFileName);
        Assert.Equal("USD", invoice.Currency);
        Assert.Equal(
            InvoiceStatus.PendingProcessing, invoice.Status);
        Assert.Empty(invoice.Items);
        Assert.Null(invoice.TransactionId);
        Assert.Equal(0m, invoice.Total);
    }

    [Fact]
    public void Constructor_EmptyUserId_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Invoice(
                Guid.Empty, "invoice.xml",
                "invoices/test.xml", new string('a', 64)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid-hash")]
    public void Constructor_InvalidHash_ThrowsException(
        string hash)
    {
        Assert.Throws<DomainException>(() =>
            new Invoice(
                _userId, "invoice.xml",
                "invoices/test.xml", hash));
    }

    [Fact]
    public void Constructor_NonHexadecimalHash_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Invoice(
                _userId, "invoice.xml",
                "invoices/test.xml", new string('z', 64)));
    }

    [Fact]
    public void Constructor_UppercaseHash_NormalizesHash()
    {
        var invoice = new Invoice(
            _userId, "invoice.xml",
            "invoices/test.xml", new string('A', 64));

        Assert.Equal(new string('a', 64), invoice.FileHash);
    }

    [Fact]
    public void StartProcessing_PendingInvoice_ChangesStatus()
    {
        var invoice = CreateInvoice();

        invoice.StartProcessing();

        Assert.Equal(InvoiceStatus.Processing, invoice.Status);
        Assert.NotNull(invoice.UpdatedAtUtc);
    }

    [Fact]
    public void StartProcessing_AlreadyProcessing_ThrowsException()
    {
        var invoice = CreateProcessingInvoice();

        Assert.Throws<DomainException>(
            () => invoice.StartProcessing());
    }

    [Fact]
    public void MarkAsFailed_ProcessingInvoice_ChangesStatus()
    {
        var invoice = CreateProcessingInvoice();

        invoice.MarkAsFailed();

        Assert.Equal(InvoiceStatus.Failed, invoice.Status);
    }

    [Fact]
    public void StartProcessing_FailedInvoice_AllowsRetry()
    {
        var invoice = CreateProcessingInvoice();

        invoice.MarkAsFailed();
        invoice.StartProcessing();

        Assert.Equal(InvoiceStatus.Processing, invoice.Status);
    }

    [Fact]
    public void MarkAsPendingReview_ProcessingInvoice_ChangesStatus()
    {
        var invoice = CreateProcessingInvoice();

        invoice.MarkAsPendingReview();

        Assert.Equal(
            InvoiceStatus.PendingReview, invoice.Status);
    }

    [Fact]
    public void MarkAsPendingReview_UnprocessedInvoice_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(
            () => invoice.MarkAsPendingReview());
    }

    [Fact]
    public void SetInvoiceDetails_ValidData_UpdatesInvoice()
    {
        var invoice = CreateProcessingInvoice();

        invoice.SetInvoiceDetails(
            "Test Supplier",
            "1234567890001",
            "001-001-000000001",
            new string('1', 49),
            _date);

        Assert.Equal("Test Supplier", invoice.SupplierName);
        Assert.Equal("1234567890001", invoice.SupplierTaxId);
        Assert.Equal(new string('1', 49), invoice.AccessKey);
        Assert.Equal(_date, invoice.IssueDate);
    }

    [Fact]
    public void SetInvoiceDetails_InvalidAccessKey_ThrowsException()
    {
        var invoice = CreateProcessingInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.SetInvoiceDetails(
                "Supplier", null, "001",
                "invalid-key", _date));
    }

    [Fact]
    public void AddItem_MultipleItems_RecalculatesTotals()
    {
        var invoice = CreateProcessingInvoice();

        invoice.AddItem("Product A", 2m, 10m, 2m, 1m);
        invoice.AddItem("Product B", 1m, 5m, 0m, 0.50m);

        Assert.Equal(2, invoice.Items.Count);
        Assert.Equal(23m, invoice.Subtotal);
        Assert.Equal(2m, invoice.DiscountTotal);
        Assert.Equal(1.50m, invoice.TaxTotal);
        Assert.Equal(24.50m, invoice.Total);
    }

    [Fact]
    public void RemoveItem_ExistingItem_RecalculatesTotals()
    {
        var invoice = CreateProcessingInvoice();

        invoice.AddItem("Product A", 1m, 10m);
        invoice.AddItem("Product B", 1m, 20m);

        var item = invoice.Items.First();

        invoice.RemoveItem(item.Id);

        Assert.Single(invoice.Items);
        Assert.Equal(20m, invoice.Total);
    }

    [Fact]
    public void RemoveItem_UnknownItem_ThrowsException()
    {
        var invoice = CreateProcessingInvoice();

        Assert.Throws<DomainException>(
            () => invoice.RemoveItem(Guid.NewGuid()));
    }

    [Fact]
    public void ClearItems_ExistingItems_ResetsTotals()
    {
        var invoice = CreateProcessingInvoice();

        invoice.AddItem("Product", 2m, 10m, 2m, 1m);
        invoice.ClearItems();

        Assert.Empty(invoice.Items);
        Assert.Equal(0m, invoice.Subtotal);
        Assert.Equal(0m, invoice.DiscountTotal);
        Assert.Equal(0m, invoice.TaxTotal);
        Assert.Equal(0m, invoice.Total);
    }

    [Fact]
    public void AddItem_UnprocessedInvoice_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, 10m));
    }

    [Fact]
    public void Confirm_ValidExpense_ConfirmsInvoice()
    {
        var invoice = CreateReviewInvoice();
        var account = CreateAccount();
        var transaction = CreateExpense(account);

        invoice.Confirm(transaction, account);

        Assert.Equal(InvoiceStatus.Confirmed, invoice.Status);
        Assert.Equal(transaction.Id, invoice.TransactionId);
    }

    [Fact]
    public void Confirm_AmountMismatch_ThrowsException()
    {
        var invoice = CreateReviewInvoice();
        var account = CreateAccount();
        var transaction = CreateExpense(account, 25m);

        Assert.Throws<DomainException>(
            () => invoice.Confirm(transaction, account));

        Assert.Equal(
            InvoiceStatus.PendingReview, invoice.Status);

        Assert.Null(invoice.TransactionId);
    }

    [Fact]
    public void Confirm_DifferentOwner_ThrowsException()
    {
        var invoice = CreateReviewInvoice();

        var account = new Account(
            Guid.NewGuid(), "Bank", AccountType.Bank);

        var transaction = CreateExpense(account);

        Assert.Throws<DomainException>(
            () => invoice.Confirm(transaction, account));
    }

    [Fact]
    public void Confirm_IncomeTransaction_ThrowsException()
    {
        var invoice = CreateReviewInvoice();
        var account = CreateAccount();

        var category = new Category(
            _userId, "Salary", CategoryType.Income);

        var transaction = Transaction.Create(
            account, category, TransactionType.Income,
            20m, "Income", _date);

        Assert.Throws<DomainException>(
            () => invoice.Confirm(transaction, account));
    }

    [Fact]
    public void Confirm_IncompleteInvoice_ThrowsException()
    {
        var invoice = CreateProcessingInvoice();
        invoice.MarkAsPendingReview();

        var account = CreateAccount();
        var transaction = CreateExpense(account);

        Assert.Throws<DomainException>(
            () => invoice.Confirm(transaction, account));
    }

    [Fact]
    public void AddItem_ConfirmedInvoice_ThrowsException()
    {
        var invoice = CreateReviewInvoice();
        var account = CreateAccount();

        invoice.Confirm(CreateExpense(account), account);

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Extra product", 1m, 5m));
    }

    [Fact]
    public void Reject_PendingReviewInvoice_ChangesStatus()
    {
        var invoice = CreateReviewInvoice();

        invoice.Reject();

        Assert.Equal(InvoiceStatus.Rejected, invoice.Status);
        Assert.Null(invoice.TransactionId);
    }

    [Fact]
    public void Reject_UnprocessedInvoice_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(
            () => invoice.Reject());
    }

    [Fact]
    public void Confirm_RejectedInvoice_ThrowsException()
    {
        var invoice = CreateReviewInvoice();
        invoice.Reject();

        var account = CreateAccount();
        var transaction = CreateExpense(account);

        Assert.Throws<DomainException>(
            () => invoice.Confirm(transaction, account));
    }
}
