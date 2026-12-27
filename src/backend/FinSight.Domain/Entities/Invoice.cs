
using FinSight.Domain.Common;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;

namespace FinSight.Domain.Entities;

public sealed class Invoice : AuditableEntity
{
    private readonly List<InvoiceItem> _items = new();

    public Guid UserId { get; private set; }

    public Guid? TransactionId { get; private set; }

    public string OriginalFileName { get; private set; } = string.Empty;

    public string StorageKey { get; private set; } = string.Empty;

    public string FileHash { get; private set; } = string.Empty;

    public string? SupplierName { get; private set; }

    public string? SupplierTaxId { get; private set; }

    public string? InvoiceNumber { get; private set; }

    public string? AccessKey { get; private set; }

    public DateOnly? IssueDate { get; private set; }

    public string Currency { get; private set; } = "USD";

    public decimal Subtotal { get; private set; }

    public decimal DiscountTotal { get; private set; }

    public decimal TaxTotal { get; private set; }

    public decimal Total { get; private set; }

    public InvoiceStatus Status { get; private set; }

    public IReadOnlyCollection<InvoiceItem> Items
        => _items.AsReadOnly();

    private Invoice()
    {
    }

    public Invoice(
        Guid userId,
        string originalFileName,
        string storageKey,
        string fileHash)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException(
                "Invoice must belong to a valid user.");
        }

        OriginalFileName = ValidateText(
            originalFileName, 255, "File name");

        StorageKey = ValidateText(
            storageKey, 500, "Storage key");

        if (string.IsNullOrWhiteSpace(fileHash)
            || fileHash.Length != 64
            || !fileHash.All(Uri.IsHexDigit))
        {
            throw new DomainException(
                "A valid SHA-256 file hash is required.");
        }

        UserId = userId;
        FileHash = fileHash.ToLowerInvariant();
        Currency = "USD";
        Status = InvoiceStatus.PendingProcessing;
    }

    public void StartProcessing()
    {
        if (Status != InvoiceStatus.PendingProcessing
            && Status != InvoiceStatus.Failed)
        {
            throw new DomainException(
                "Invoice cannot enter processing from its current state.");
        }

        Status = InvoiceStatus.Processing;

        MarkAsUpdated();
    }

    public void SetInvoiceDetails(
        string supplierName,
        string? supplierTaxId,
        string invoiceNumber,
        string? accessKey,
        DateOnly issueDate)
    {
        EnsureEditable();

        string validSupplierName = ValidateText(
            supplierName, 200, "Supplier name");

        string validInvoiceNumber = ValidateText(
            invoiceNumber, 50, "Invoice number");

        string? validTaxId = ValidateOptionalText(
            supplierTaxId, 30, "Supplier tax ID");

        string? validAccessKey = ValidateOptionalText(
            accessKey, 49, "Access key");

        if (validAccessKey is not null
            && (validAccessKey.Length != 49
                || !validAccessKey.All(c => c is >= '0' and <= '9')))
        {
            throw new DomainException(
                "Access key must contain exactly 49 digits.");
        }

        if (issueDate == default)
        {
            throw new DomainException(
                "Invoice issue date is required.");
        }

        SupplierName = validSupplierName;
        SupplierTaxId = validTaxId;
        InvoiceNumber = validInvoiceNumber;
        AccessKey = validAccessKey;
        IssueDate = issueDate;

        MarkAsUpdated();
    }


    public void AddItem(
        string description,
        decimal quantity,
        decimal unitPrice,
        decimal discount = 0m,
        decimal taxAmount = 0m)
    {
        EnsureEditable();

        var item = new InvoiceItem(
            Id,
            description,
            quantity,
            unitPrice,
            discount,
            taxAmount);

        var newSubtotal =
            new Money(Subtotal).Add(new Money(item.Subtotal));

        var newDiscountTotal =
            new Money(DiscountTotal).Add(new Money(item.Discount));

        var newTaxTotal =
            new Money(TaxTotal).Add(new Money(item.TaxAmount));

        var newTotal =
            new Money(Total).Add(new Money(item.Total));

        _items.Add(item);

        Subtotal = newSubtotal.Amount;
        DiscountTotal = newDiscountTotal.Amount;
        TaxTotal = newTaxTotal.Amount;
        Total = newTotal.Amount;

        MarkAsUpdated();
    }


    public void RemoveItem(Guid itemId)
    {
        EnsureEditable();

        var item = _items.FirstOrDefault(
            item => item.Id == itemId);

        if (item is null)
        {
            throw new DomainException(
                "Invoice item was not found.");
        }

        _items.Remove(item);

        RecalculateTotals();

        MarkAsUpdated();
    }

    public void ClearItems()
    {
        EnsureEditable();

        _items.Clear();

        RecalculateTotals();

        MarkAsUpdated();
    }

    public void MarkAsPendingReview()
    {
        if (Status != InvoiceStatus.Processing)
        {
            throw new DomainException(
                "Invoice must be processing before review.");
        }

        Status = InvoiceStatus.PendingReview;

        MarkAsUpdated();
    }

    public void MarkAsFailed()
    {
        if (Status != InvoiceStatus.Processing)
        {
            throw new DomainException(
                "Only processing invoices can fail.");
        }

        Status = InvoiceStatus.Failed;

        MarkAsUpdated();
    }

    public void Reject()
    {
        if (Status != InvoiceStatus.PendingReview)
        {
            throw new DomainException(
                "Only invoices pending review can be rejected.");
        }

        Status = InvoiceStatus.Rejected;

        MarkAsUpdated();
    }

    public void Confirm(
        Transaction transaction,
        Account account)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        ArgumentNullException.ThrowIfNull(account);

        if (Status != InvoiceStatus.PendingReview)
        {
            throw new DomainException(
                "Invoice must be pending review.");
        }

        if (string.IsNullOrWhiteSpace(SupplierName)
            || string.IsNullOrWhiteSpace(InvoiceNumber)
            || IssueDate is null)
        {
            throw new DomainException(
                "Invoice details are incomplete.");
        }

        if (_items.Count == 0 || Total <= 0m)
        {
            throw new DomainException(
                "Invoice requires items and a positive total.");
        }

        if (account.UserId != UserId
            || transaction.AccountId != account.Id)
        {
            throw new DomainException(
                "Invoice and transaction must belong to the same user.");
        }

        if (account.Currency != Currency)
        {
            throw new DomainException(
                "Invoice and account currencies must match.");
        }

        if (transaction.Type != TransactionType.Expense)
        {
            throw new DomainException(
                "Invoice requires an expense transaction.");
        }

        if (transaction.Amount != Total)
        {
            throw new DomainException(
                "Transaction amount must match the invoice total.");
        }

        TransactionId = transaction.Id;
        Status = InvoiceStatus.Confirmed;

        MarkAsUpdated();
    }

    private void RecalculateTotals()
    {
        Subtotal = _items.Sum(item => item.Subtotal);
        DiscountTotal = _items.Sum(item => item.Discount);
        TaxTotal = _items.Sum(item => item.TaxAmount);
        Total = _items.Sum(item => item.Total);
    }

    private void EnsureEditable()
    {
        if (Status != InvoiceStatus.Processing
            && Status != InvoiceStatus.PendingReview)
        {
            throw new DomainException(
                "Invoice cannot be modified in its current state.");
        }
    }

    private static string ValidateText(
        string value,
        int maxLength,
        string fieldName)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new DomainException(
                $"{fieldName} is required.");
        }

        string trimmed = value.Trim();

        if (trimmed.Length > maxLength)
        {
            throw new DomainException(
                $"{fieldName} cannot exceed {maxLength} characters.");
        }

        return trimmed;
    }

    private static string? ValidateOptionalText(
        string? value,
        int maxLength,
        string fieldName)
    {
        return string.IsNullOrWhiteSpace(value)
            ? null
            : ValidateText(value, maxLength, fieldName);
    }
}
