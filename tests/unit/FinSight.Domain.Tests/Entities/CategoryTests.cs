
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class CategoryTests
{
    private readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public void Constructor_ValidData_CreatesCategory()
    {
        var category = new Category(
            _userId,
            "Food",
            CategoryType.Expense);

        Assert.NotEqual(Guid.Empty, category.Id);
        Assert.Equal(_userId, category.UserId);
        Assert.Equal("Food", category.Name);
        Assert.Equal(CategoryType.Expense, category.Type);
        Assert.False(category.IsSystem);
        Assert.True(category.IsActive);
    }

    [Fact]
    public void Constructor_SystemCategory_SetsSystemFlag()
    {
        var category = new Category(
            _userId,
            "Salary",
            CategoryType.Income,
            isSystem: true);

        Assert.True(category.IsSystem);
    }

    [Fact]
    public void Constructor_EmptyUserId_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Category(
                Guid.Empty,
                "Food",
                CategoryType.Expense));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Constructor_InvalidName_ThrowsException(
        string name)
    {
        Assert.Throws<DomainException>(() =>
            new Category(
                _userId,
                name,
                CategoryType.Expense));
    }

    [Fact]
    public void Constructor_NameTooLong_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Category(
                _userId,
                new string('A', 101),
                CategoryType.Expense));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void Constructor_InvalidCategoryType_ThrowsException(
        int type)
    {
        Assert.Throws<DomainException>(() =>
            new Category(
                _userId,
                "Food",
                (CategoryType)type));
    }

    [Fact]
    public void Rename_ValidName_UpdatesCategory()
    {
        var category = new Category(
            _userId,
            "Food",
            CategoryType.Expense);

        category.Rename("Groceries");

        Assert.Equal("Groceries", category.Name);
        Assert.NotNull(category.UpdatedAtUtc);
    }

    [Fact]
    public void Rename_SystemCategory_IsAllowed()
    {
        var category = new Category(
            _userId,
            "Food",
            CategoryType.Expense,
            isSystem: true);

        category.Rename("Food and Groceries");

        Assert.Equal(
            "Food and Groceries",
            category.Name);

        Assert.True(category.IsSystem);
    }

    [Fact]
    public void Deactivate_ActiveCategory_DeactivatesCategory()
    {
        var category = new Category(
            _userId,
            "Food",
            CategoryType.Expense);

        category.Deactivate();

        Assert.False(category.IsActive);
        Assert.NotNull(category.UpdatedAtUtc);
    }

    [Fact]
    public void Activate_InactiveCategory_ActivatesCategory()
    {
        var category = new Category(
            _userId,
            "Food",
            CategoryType.Expense);

        category.Deactivate();
        category.Activate();

        Assert.True(category.IsActive);
    }
}
