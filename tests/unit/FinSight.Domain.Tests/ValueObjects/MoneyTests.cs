
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;
using Xunit;

namespace FinSight.Domain.Tests.ValueObjects;

public sealed class MoneyTests
{
    [Fact]
    public void Constructor_ValidAmount_CreatesMoney()
    {
        var money = new Money(100.50m);

        Assert.Equal(100.50m, money.Amount);
        Assert.Equal("USD", money.Currency);
    }

    [Fact]
    public void Constructor_NegativeAmount_IsAllowed()
    {
        var money = new Money(-50m);

        Assert.True(money.IsNegative);
    }

    [Fact]
    public void Constructor_UnsupportedCurrency_ThrowsException()
    {
        Assert.Throws<DomainException>(
            () => new Money(100m, "EUR"));
    }

    [Fact]
    public void Constructor_ExcessivePrecision_ThrowsException()
    {
        Assert.Throws<DomainException>(
            () => new Money(10.123m));
    }

    [Fact]
    public void Constructor_AmountOutsideRange_ThrowsException()
    {
        Assert.Throws<DomainException>(
            () => new Money(Money.MaxAmount + 0.01m));
    }

    [Fact]
    public void Add_ValidAmounts_ReturnsCorrectResult()
    {
        var first = new Money(100.50m);
        var second = new Money(50.25m);

        var result = first.Add(second);

        Assert.Equal(150.75m, result.Amount);
    }

    [Fact]
    public void Subtract_ValidAmounts_ReturnsCorrectResult()
    {
        var first = new Money(100m);
        var second = new Money(150m);

        var result = first.Subtract(second);

        Assert.Equal(-50m, result.Amount);
    }

    [Fact]
    public void Equality_SameValues_ReturnsTrue()
    {
        var first = new Money(100m);
        var second = new Money(100m);

        Assert.Equal(first, second);
    }

    [Fact]
    public void Zero_ReturnsZeroAmount()
    {
        Assert.True(Money.Zero.IsZero);
        Assert.Equal(0m, Money.Zero.Amount);
    }

    [Fact]
    public void Add_DoesNotModifyOriginalMoney()
    {
        var original = new Money(100m);

        var result = original.Add(new Money(50m));

        Assert.Equal(100m, original.Amount);
        Assert.Equal(150m, result.Amount);
    }
}
