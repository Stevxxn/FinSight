
using FinSight.Domain.Common;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;

namespace FinSight.Domain.Entities;

public sealed class InvoiceItem : BaseEntity
{
    private const decimal MaxPreciseValue =
        999_999_999_999.999999m;

    public Guid InvoiceId { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public decimal Quantity { get; private set; }

    public decimal UnitPrice { get; private set; }

    public decimal Discount { get; private set; }

    public decimal TaxAmount { get; private set; }

    public decimal Subtotal { get; private set; }

    public decimal Total { get; private set; }

    private InvoiceItem()
    {
    }

    internal InvoiceItem(
        Guid invoiceId,
        string description,
        decimal quantity,
        decimal unitPrice,
        decimal discount,
        decimal taxAmount)
    {
        if (invoiceId == Guid.Empty)
        {
            throw new DomainException(
                "Invoice ID is required.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainException(
                "Item description is required.");
        }

        string normalizedDescription = description.Trim();

        if (normalizedDescription.Length > 300)
        {
            throw new DomainException(
                "Item description cannot exceed 300 characters.");
        }

        if (quantity <= 0m)
        {
            throw new DomainException(
                "Quantity must be greater than zero.");
        }

        if (unitPrice < 0m)
        {
            throw new DomainException(
                "Unit price cannot be negative.");
        }

        ValidatePreciseValue(quantity, "Quantity");
        ValidatePreciseValue(unitPrice, "Unit price");

        var discountMoney = new Money(discount);
        var taxMoney = new Money(taxAmount);

        if (discountMoney.IsNegative)
        {
            throw new DomainException(
                "Discount cannot be negative.");
        }

        if (taxMoney.IsNegative)
        {
            throw new DomainException(
                "Tax amount cannot be negative.");
        }

        decimal grossAmount = decimal.Round(
            quantity * unitPrice,
            2,
            MidpointRounding.AwayFromZero);

        var grossMoney = new Money(grossAmount);

        if (discountMoney.Amount > grossMoney.Amount)
        {
            throw new DomainException(
                "Discount cannot exceed the gross amount.");
        }

        var subtotalMoney =
            grossMoney.Subtract(discountMoney);

        var totalMoney =
            subtotalMoney.Add(taxMoney);

        InvoiceId = invoiceId;
        Description = normalizedDescription;
        Quantity = quantity;
        UnitPrice = unitPrice;
        Discount = discountMoney.Amount;
        TaxAmount = taxMoney.Amount;
        Subtotal = subtotalMoney.Amount;
        Total = totalMoney.Amount;
    }

    private static void ValidatePreciseValue(
        decimal value,
        string fieldName)
    {
        if (value > MaxPreciseValue)
        {
            throw new DomainException(
                $"{fieldName} exceeds the supported range.");
        }

        if (decimal.Round(value, 6) != value)
        {
            throw new DomainException(
                $"{fieldName} cannot have more than six decimal places.");
        }
    }
}
