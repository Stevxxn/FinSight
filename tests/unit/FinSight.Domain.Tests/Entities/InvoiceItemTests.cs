
using FinSight.Domain.Entities;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class InvoiceItemTests
{
    private Invoice CreateInvoice()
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
    public void AddItem_ValidData_CalculatesCorrectTotal()
    {
        var invoice = CreateInvoice();

        invoice.AddItem(
            "Product", 2m, 10m, 2m, 1.50m);

        var item = Assert.Single(invoice.Items);

        Assert.Equal(invoice.Id, item.InvoiceId);
        Assert.Equal("Product", item.Description);
        Assert.Equal(2m, item.Quantity);
        Assert.Equal(10m, item.UnitPrice);
        Assert.Equal(2m, item.Discount);
        Assert.Equal(1.50m, item.TaxAmount);
        Assert.Equal(18m, item.Subtotal);
        Assert.Equal(19.50m, item.Total);
    }

    [Fact]
    public void AddItem_FractionalQuantity_CalculatesTotal()
    {
        var invoice = CreateInvoice();

        invoice.AddItem("Rice", 0.750m, 2.50m);

        var item = Assert.Single(invoice.Items);

        Assert.Equal(1.88m, item.Total);
    }

    [Fact]
    public void AddItem_ZeroPrice_IsAllowed()
    {
        var invoice = CreateInvoice();

        invoice.AddItem("Free product", 1m, 0m);

        Assert.Equal(0m, Assert.Single(invoice.Items).Total);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AddItem_InvalidQuantity_ThrowsException(
        int quantity)
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", quantity, 10m));
    }

    [Fact]
    public void AddItem_NegativePrice_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, -10m));
    }

    [Fact]
    public void AddItem_NegativeDiscount_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, 10m, -1m));
    }

    [Fact]
    public void AddItem_NegativeTax_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, 10m, 0m, -1m));
    }

    [Fact]
    public void AddItem_ExcessiveDiscount_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, 10m, 11m));
    }

    [Fact]
    public void AddItem_ExcessiveQuantityPrecision_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1.1234567m, 10m));
    }

    [Fact]
    public void AddItem_ExcessivePricePrecision_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, 10.1234567m));
    }

    [Fact]
    public void AddItem_ExcessiveTaxPrecision_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Product", 1m, 10m, 0m, 1.123m));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AddItem_InvalidDescription_ThrowsException(
        string description)
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(description, 1m, 10m));
    }

    [Fact]
    public void AddItem_DescriptionTooLong_ThrowsException()
    {
        var invoice = CreateInvoice();

        Assert.Throws<DomainException>(() =>
            invoice.AddItem(new string('A', 301), 1m, 10m));
    }

    [Fact]
    public void AddItem_InvalidData_DoesNotModifyInvoice()
    {
        var invoice = CreateInvoice();

        invoice.AddItem("Valid product", 1m, 10m);

        Assert.Throws<DomainException>(() =>
            invoice.AddItem("Invalid product", 0m, 10m));

        Assert.Single(invoice.Items);
        Assert.Equal(10m, invoice.Total);
    }
}
