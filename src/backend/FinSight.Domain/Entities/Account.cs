
using FinSight.Domain.Common;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;

namespace FinSight.Domain.Entities;

public sealed class Account : AuditableEntity
{
    public Guid UserId { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public AccountType Type { get; private set; }

    public decimal OpeningBalance { get; private set; }

    public string Currency { get; private set; } = "USD";

    public bool IsActive { get; private set; } = true;

    private Account()
    {
    }

    public Account(
        Guid userId,
        string name,
        AccountType type,
        decimal openingBalance = 0m)
    {
        if (userId == Guid.Empty)
        {
            throw new DomainException(
                "Account must belong to a valid user.");
        }

        ValidateName(name);

        if (!Enum.IsDefined(type))
        {
            throw new DomainException(
                "Invalid account type.");
        }

        var money = new Money(openingBalance);

        UserId = userId;
        Name = name.Trim();
        Type = type;
        OpeningBalance = money.Amount;
        Currency = money.Currency;
        IsActive = true;
    }

    public void Rename(string name)
    {
        ValidateName(name);

        Name = name.Trim();

        MarkAsUpdated();
    }

    public void Deactivate()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;

        MarkAsUpdated();
    }

    public void Activate()
    {
        if (IsActive)
        {
            return;
        }

        IsActive = true;

        MarkAsUpdated();
    }

    private static void ValidateName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException(
                "Account name is required.");
        }

        if (name.Trim().Length > 100)
        {
            throw new DomainException(
                "Account name cannot exceed 100 characters.");
        }
    }
}
