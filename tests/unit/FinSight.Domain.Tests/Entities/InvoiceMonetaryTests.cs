
using FinSight.Domain.Entities;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class InvoiceMonetaryTests
{
    private static Invoice CreateInvoice()
    {
        var invoice = new Invoice(
            Guid.NewGuid(),
            "invoice.xml",
            "invoices/test.xml",
            new string('a', 64));

        invoice.StartProcessing();

        return invoice;
    }

    [Fact]
    public void AddItem_ExcessiveQuantity_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Product", decimal.MaxValue, 10m));

        Assert.Empty(invoice.Items);
    }

    [Fact]
    public void AddItem_ExcessiveUnitPrice_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Product", 1m, decimal.MaxValue));

        Assert.Empty(invoice.Items);
    }

    [Fact]
    public void AddItem_ExcessiveGrossAmount_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Product",
                100_000_000m,
                100_000_000m));

        Assert.Empty(invoice.Items);
        Assert.Equal(0m, invoice.Total);
    }

    [Fact]
    public void AddItem_ExcessiveTax_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Product",
                1m,
                10m,
                0m,
                Money.MaxAmount + 0.01m));
    }

    [Fact]
    public void AddItem_ExcessiveDiscount_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Product",
                1m,
                10m,
                Money.MaxAmount + 0.01m));
    }

    [Fact]
    public void AddItem_TaxCausesOverflow_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Product",
                1m,
                10m,
                0m,
                Money.MaxAmount));

        Assert.Empty(invoice.Items);
    }

    [Fact]
    public void AddItem_MaximumTotal_IsAllowed()
    {
        var invoice = CreateInvoice();

        invoice.AddItem(
            "Product",
            1m,
            10m,
            0m,
            Money.MaxAmount - 10m);

        Assert.Equal(Money.MaxAmount, invoice.Total);
        Assert.Single(invoice.Items);
    }

    [Fact]
    public void AddItem_AggregateOverflow_PreservesInvoice()
    {
        var invoice = CreateInvoice();

        invoice.AddItem(
            "First product",
            1m,
            10m,
            0m,
            Money.MaxAmount - 10m);

        var previousTimestamp = invoice.UpdatedAtUtc;

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Second product", 1m, 0.01m));

        Assert.Single(invoice.Items);
        Assert.Equal(10m, invoice.Subtotal);
        Assert.Equal(0m, invoice.DiscountTotal);
        Assert.Equal(
            Money.MaxAmount - 10m,
            invoice.TaxTotal);
        Assert.Equal(Money.MaxAmount, invoice.Total);
        Assert.Equal(
            previousTimestamp,
            invoice.UpdatedAtUtc);
    }

    [Fact]
    public void AddItem_DiscountAggregateOverflow_PreservesInvoice()
    {
        var invoice = CreateInvoice();

        const decimal gross = 5_000_000_000_000_000m;

        invoice.AddItem(
            "First product",
            100_000_000m,
            50_000_000m,
            gross);

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(
                "Second product",
                100_000_000m,
                50_000_000m,
                gross));

        Assert.Single(invoice.Items);
        Assert.Equal(gross, invoice.DiscountTotal);
        Assert.Equal(0m, invoice.Total);
    }
}
