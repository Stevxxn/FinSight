
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class TransactionTests
{
    private readonly Guid _userId = Guid.NewGuid();

    private readonly DateOnly _date = new(2027, 1, 15);

    private Account CreateAccount()
    {
        return new Account(
            _userId,
            "Personal Bank",
            AccountType.Bank,
            100m);
    }

    private Category CreateCategory(
        CategoryType type = CategoryType.Expense)
    {
        return new Category(_userId, "Test Category", type);
    }

    [Fact]
    public void Create_ValidIncome_CreatesTransaction()
    {
        var account = CreateAccount();
        var category = CreateCategory(CategoryType.Income);

        var transaction = Transaction.Create(
            account, category, TransactionType.Income,
            800m, "Salary", _date);

        Assert.NotEqual(Guid.Empty, transaction.Id);
        Assert.Equal(account.Id, transaction.AccountId);
        Assert.Equal(category.Id, transaction.CategoryId);
        Assert.Equal(800m, transaction.Amount);
        Assert.Equal(TransactionType.Income, transaction.Type);
        Assert.Equal("Salary", transaction.Description);
        Assert.Equal(_date, transaction.TransactionDate);
        Assert.Null(transaction.TransferId);
        Assert.Equal(800m, transaction.GetSignedAmount());
    }

    [Fact]
    public void Create_ValidExpense_ReturnsNegativeSignedAmount()
    {
        var transaction = Transaction.Create(
            CreateAccount(), CreateCategory(),
            TransactionType.Expense,
            25.50m, "Internet", _date);

        Assert.Equal(25.50m, transaction.Amount);
        Assert.Equal(-25.50m, transaction.GetSignedAmount());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Create_NonPositiveAmount_ThrowsException(
        int amount)
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(),
                TransactionType.Expense,
                amount, "Test", _date));
    }

    [Fact]
    public void Create_ExcessivePrecision_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(),
                TransactionType.Expense,
                10.123m, "Test", _date));
    }

    [Fact]
    public void Create_InactiveAccount_ThrowsException()
    {
        var account = CreateAccount();
        account.Deactivate();

        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                account, CreateCategory(),
                TransactionType.Expense,
                10m, "Test", _date));
    }

    [Fact]
    public void Create_InactiveCategory_ThrowsException()
    {
        var category = CreateCategory();
        category.Deactivate();

        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), category,
                TransactionType.Expense,
                10m, "Test", _date));
    }

    [Fact]
    public void Create_DifferentOwners_ThrowsException()
    {
        var category = new Category(
            Guid.NewGuid(),
            "Food",
            CategoryType.Expense);

        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), category,
                TransactionType.Expense,
                10m, "Test", _date));
    }

    [Theory]
    [InlineData(TransactionType.Income, CategoryType.Expense)]
    [InlineData(TransactionType.Expense, CategoryType.Income)]
    public void Create_CategoryTypeMismatch_ThrowsException(
        TransactionType transactionType,
        CategoryType categoryType)
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(categoryType),
                transactionType, 10m, "Test", _date));
    }

    [Theory]
    [InlineData(TransactionType.TransferIn)]
    [InlineData(TransactionType.TransferOut)]
    [InlineData((TransactionType)99)]
    public void Create_InvalidDirectType_ThrowsException(
        TransactionType type)
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(),
                type, 10m, "Test", _date));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Create_InvalidDescription_ThrowsException(
        string description)
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(),
                TransactionType.Expense,
                10m, description, _date));
    }

    [Fact]
    public void Create_DescriptionTooLong_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(),
                TransactionType.Expense,
                10m, new string('A', 251), _date));
    }

    [Fact]
    public void Create_DefaultDate_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(), CreateCategory(),
                TransactionType.Expense,
                10m, "Test", default));
    }

    [Fact]
    public void Create_ExpenseExceedsOpeningBalance_IsAllowed()
    {
        var transaction = Transaction.Create(
            CreateAccount(), CreateCategory(),
            TransactionType.Expense,
            500m, "Large expense", _date);

        Assert.Equal(-500m, transaction.GetSignedAmount());
    }
}
