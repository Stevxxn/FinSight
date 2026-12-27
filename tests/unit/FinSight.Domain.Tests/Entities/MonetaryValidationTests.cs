
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class MonetaryValidationTests
{
    private readonly Guid _userId = Guid.NewGuid();

    private readonly DateOnly _date = new(2027, 1, 15);

    private const decimal ExcessiveAmount =
        Money.MaxAmount + 0.01m;

    private Account CreateAccount()
    {
        return new Account(
            _userId, "Bank", AccountType.Bank);
    }

    private Category CreateCategory()
    {
        return new Category(
            _userId, "Food", CategoryType.Expense);
    }

    [Fact]
    public void Account_ExcessiveBalance_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Account(
                _userId, "Bank",
                AccountType.Bank, ExcessiveAmount));
    }

    [Fact]
    public void Account_ExcessiveNegativeBalance_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Account(
                _userId, "Bank",
                AccountType.Bank, -ExcessiveAmount));
    }

    [Fact]
    public void Account_MaximumBalance_IsAllowed()
    {
        var account = new Account(
            _userId, "Bank",
            AccountType.Bank, Money.MaxAmount);

        Assert.Equal(
            Money.MaxAmount, account.OpeningBalance);
    }

    [Fact]
    public void Transaction_ExcessiveAmount_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            Transaction.Create(
                CreateAccount(),
                CreateCategory(),
                TransactionType.Expense,
                ExcessiveAmount,
                "Expense",
                _date));
    }

    [Fact]
    public void Transfer_ExcessiveAmount_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateAccount(),
                CreateAccount(),
                ExcessiveAmount,
                "Transfer",
                _date));
    }

    [Fact]
    public void Budget_ExcessiveAmount_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Budget(
                CreateCategory(),
                ExcessiveAmount,
                1,
                2027));
    }

    [Fact]
    public void Budget_UpdateExcessiveAmount_PreservesAmount()
    {
        var budget = new Budget(
            CreateCategory(), 250m, 1, 2027);

        Assert.Throws<DomainException>(
            () => budget.UpdateAmount(ExcessiveAmount));

        Assert.Equal(250m, budget.Amount);
    }

    [Fact]
    public void Budget_GetPeriod_ReturnsCorrectPeriod()
    {
        var budget = new Budget(
            CreateCategory(), 250m, 2, 2028);

        var period = budget.GetPeriod();

        Assert.Equal(
            new DateOnly(2028, 2, 1),
            period.StartDate);

        Assert.Equal(
            new DateOnly(2028, 2, 29),
            period.EndDate);
    }
}
