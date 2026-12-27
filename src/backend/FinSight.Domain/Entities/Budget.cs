
using FinSight.Domain.Common;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;

namespace FinSight.Domain.Entities;

public sealed class Budget : AuditableEntity
{
    public Guid CategoryId { get; private set; }

    public decimal Amount { get; private set; }

    public int Month { get; private set; }

    public int Year { get; private set; }

    private Budget()
    {
    }

    public Budget(
        Category category,
        decimal amount,
        int month,
        int year)
    {
        ArgumentNullException.ThrowIfNull(category);

        if (!category.IsActive)
        {
            throw new DomainException(
                "Category is inactive.");
        }

        if (category.Type != CategoryType.Expense)
        {
            throw new DomainException(
                "Budgets require an expense category.");
        }

        var period = new MonthlyPeriod(month, year);
        var money = ValidateAmount(amount);

        CategoryId = category.Id;
        Amount = money.Amount;
        Month = period.Month;
        Year = period.Year;
    }

    public void UpdateAmount(decimal amount)
    {
        var money = ValidateAmount(amount);

        Amount = money.Amount;

        MarkAsUpdated();
    }

    public MonthlyPeriod GetPeriod()
    {
        return new MonthlyPeriod(Month, Year);
    }

    private static Money ValidateAmount(decimal amount)
    {
        var money = new Money(amount);

        if (!money.IsPositive)
        {
            throw new DomainException(
                "Budget amount must be greater than zero.");
        }

        return money;
    }
}
