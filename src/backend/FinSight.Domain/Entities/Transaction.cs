
using FinSight.Domain.Common;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;

namespace FinSight.Domain.Entities;

public sealed class Transaction : AuditableEntity
{
    public Guid AccountId { get; private set; }

    public Guid? CategoryId { get; private set; }

    public Guid? TransferId { get; private set; }

    public TransactionType Type { get; private set; }

    public decimal Amount { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public DateOnly TransactionDate { get; private set; }

    private Transaction()
    {
    }

    private Transaction(
        Guid accountId,
        Guid? categoryId,
        Guid? transferId,
        TransactionType type,
        decimal amount,
        string description,
        DateOnly transactionDate)
    {
        if (accountId == Guid.Empty)
        {
            throw new DomainException(
                "Transaction requires a valid account.");
        }

        if (!Enum.IsDefined(type))
        {
            throw new DomainException(
                "Invalid transaction type.");
        }

        var money = new Money(amount);

        if (!money.IsPositive)
        {
            throw new DomainException(
                "Transaction amount must be greater than zero.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainException(
                "Transaction description is required.");
        }

        if (description.Trim().Length > 250)
        {
            throw new DomainException(
                "Transaction description cannot exceed 250 characters.");
        }

        if (transactionDate == default)
        {
            throw new DomainException(
                "Transaction date is required.");
        }

        AccountId = accountId;
        CategoryId = categoryId;
        TransferId = transferId;
        Type = type;
        Amount = money.Amount;
        Description = description.Trim();
        TransactionDate = transactionDate;
    }

    public static Transaction Create(
        Account account,
        Category category,
        TransactionType type,
        decimal amount,
        string description,
        DateOnly transactionDate)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(category);

        if (!account.IsActive)
        {
            throw new DomainException(
                "Account is inactive.");
        }

        if (!category.IsActive)
        {
            throw new DomainException(
                "Category is inactive.");
        }

        if (account.UserId != category.UserId)
        {
            throw new DomainException(
                "Account and category must belong to the same user.");
        }

        if (type is not TransactionType.Income
            and not TransactionType.Expense)
        {
            throw new DomainException(
                "Only income and expense transactions can be created directly.");
        }

        if (type == TransactionType.Income
            && category.Type != CategoryType.Income)
        {
            throw new DomainException(
                "Income transactions require an income category.");
        }

        if (type == TransactionType.Expense
            && category.Type != CategoryType.Expense)
        {
            throw new DomainException(
                "Expense transactions require an expense category.");
        }

        return new Transaction(
            account.Id,
            category.Id,
            null,
            type,
            amount,
            description,
            transactionDate);
    }

    internal static Transaction CreateTransferMovement(
        Guid accountId,
        Guid transferId,
        TransactionType type,
        decimal amount,
        string description,
        DateOnly transactionDate)
    {
        if (transferId == Guid.Empty)
        {
            throw new DomainException(
                "Transfer movement requires a valid transfer.");
        }

        if (type is not TransactionType.TransferIn
            and not TransactionType.TransferOut)
        {
            throw new DomainException(
                "Invalid transfer movement type.");
        }

        return new Transaction(
            accountId,
            null,
            transferId,
            type,
            amount,
            description,
            transactionDate);
    }

    public decimal GetSignedAmount()
    {
        return Type switch
        {
            TransactionType.Income => Amount,
            TransactionType.TransferIn => Amount,
            TransactionType.Expense => -Amount,
            TransactionType.TransferOut => -Amount,
            _ => throw new DomainException(
                "Invalid transaction type.")
        };
    }
}
