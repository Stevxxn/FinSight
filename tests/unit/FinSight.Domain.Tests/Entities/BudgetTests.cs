
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class BudgetTests
{
    private readonly Guid _userId = Guid.NewGuid();

    private Category CreateCategory()
    {
        return new Category(
            _userId, "Food", CategoryType.Expense);
    }

    [Fact]
    public void Constructor_ValidData_CreatesBudget()
    {
        var category = CreateCategory();

        var budget = new Budget(category, 250m, 1, 2027);

        Assert.NotEqual(Guid.Empty, budget.Id);
        Assert.Equal(category.Id, budget.CategoryId);
        Assert.Equal(250m, budget.Amount);
        Assert.Equal(1, budget.Month);
        Assert.Equal(2027, budget.Year);
    }

    [Fact]
    public void Constructor_IncomeCategory_ThrowsException()
    {
        var category = new Category(
            _userId, "Salary", CategoryType.Income);

        Assert.Throws<DomainException>(() =>
            new Budget(category, 250m, 1, 2027));
    }

    [Fact]
    public void Constructor_InactiveCategory_ThrowsException()
    {
        var category = CreateCategory();
        category.Deactivate();

        Assert.Throws<DomainException>(() =>
            new Budget(category, 250m, 1, 2027));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    [InlineData(-1)]
    public void Constructor_InvalidMonth_ThrowsException(
        int month)
    {
        Assert.Throws<DomainException>(() =>
            new Budget(CreateCategory(), 250m, month, 2027));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void Constructor_InvalidYear_ThrowsException(
        int year)
    {
        Assert.Throws<DomainException>(() =>
            new Budget(CreateCategory(), 250m, 1, year));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Constructor_InvalidAmount_ThrowsException(
        int amount)
    {
        Assert.Throws<DomainException>(() =>
            new Budget(CreateCategory(), amount, 1, 2027));
    }

    [Fact]
    public void Constructor_ExcessivePrecision_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Budget(CreateCategory(), 250.123m, 1, 2027));
    }

    [Fact]
    public void UpdateAmount_ValidAmount_UpdatesBudget()
    {
        var budget = new Budget(
            CreateCategory(), 250m, 1, 2027);

        budget.UpdateAmount(400m);

        Assert.Equal(400m, budget.Amount);
        Assert.NotNull(budget.UpdatedAtUtc);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void UpdateAmount_InvalidAmount_PreservesBudget(
        int amount)
    {
        var budget = new Budget(
            CreateCategory(), 250m, 1, 2027);

        Assert.Throws<DomainException>(
            () => budget.UpdateAmount(amount));

        Assert.Equal(250m, budget.Amount);
    }
}
