
using FinSight.Domain.Common;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using FinSight.Domain.ValueObjects;

namespace FinSight.Domain.Entities;

public sealed class Transfer : AuditableEntity
{
    private readonly List<Transaction> _transactions = new();

    public Guid SourceAccountId { get; private set; }

    public Guid TargetAccountId { get; private set; }

    public decimal Amount { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public DateOnly TransferDate { get; private set; }

    public IReadOnlyCollection<Transaction> Transactions
        => _transactions.AsReadOnly();

    private Transfer()
    {
    }

    public Transfer(
        Account sourceAccount,
        Account targetAccount,
        decimal amount,
        string description,
        DateOnly transferDate)
    {
        ArgumentNullException.ThrowIfNull(sourceAccount);
        ArgumentNullException.ThrowIfNull(targetAccount);

        if (sourceAccount.Id == targetAccount.Id)
        {
            throw new DomainException(
                "Source and target accounts must be different.");
        }

        if (sourceAccount.UserId != targetAccount.UserId)
        {
            throw new DomainException(
                "Both accounts must belong to the same user.");
        }

        if (!sourceAccount.IsActive || !targetAccount.IsActive)
        {
            throw new DomainException(
                "Both accounts must be active.");
        }

        if (sourceAccount.Currency != targetAccount.Currency)
        {
            throw new DomainException(
                "Both accounts must use the same currency.");
        }

        var money = new Money(amount);

        if (!money.IsPositive)
        {
            throw new DomainException(
                "Transfer amount must be greater than zero.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new DomainException(
                "Transfer amount cannot have more than two decimal places.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainException(
                "Transfer description is required.");
        }

        if (description.Trim().Length > 250)
        {
            throw new DomainException(
                "Transfer description cannot exceed 250 characters.");
        }

        if (transferDate == default)
        {
            throw new DomainException(
                "Transfer date is required.");
        }

        SourceAccountId = sourceAccount.Id;
        TargetAccountId = targetAccount.Id;
        Amount = money.Amount;
        Description = description.Trim();
        TransferDate = transferDate;

        _transactions.Add(
            Transaction.CreateTransferMovement(
                SourceAccountId,
                Id,
                TransactionType.TransferOut,
                Amount,
                Description,
                TransferDate));

        _transactions.Add(
            Transaction.CreateTransferMovement(
                TargetAccountId,
                Id,
                TransactionType.TransferIn,
                Amount,
                Description,
                TransferDate));
    }
}
