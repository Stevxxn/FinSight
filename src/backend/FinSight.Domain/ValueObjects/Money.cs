
using FinSight.Domain.Exceptions;

namespace FinSight.Domain.ValueObjects;

public sealed record Money
{
    public const string SupportedCurrency = "USD";

    public const decimal MaxAmount =
        9_999_999_999_999_999.99m;

    public decimal Amount { get; }

    public string Currency { get; }

    public Money(
        decimal amount,
        string currency = SupportedCurrency)
    {
        if (string.IsNullOrWhiteSpace(currency))
        {
            throw new DomainException(
                "Currency is required.");
        }

        string normalizedCurrency =
            currency.Trim().ToUpperInvariant();

        if (normalizedCurrency != SupportedCurrency)
        {
            throw new DomainException(
                "Only USD is currently supported.");
        }

        if (amount < -MaxAmount || amount > MaxAmount)
        {
            throw new DomainException(
                "Amount exceeds the supported monetary range.");
        }

        if (decimal.Round(amount, 2) != amount)
        {
            throw new DomainException(
                "Amount cannot have more than two decimal places.");
        }

        Amount = amount;
        Currency = normalizedCurrency;
    }

    public static Money Zero =>
        new(0m);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);

        return new Money(
            Amount + other.Amount,
            Currency);
    }

    public Money Subtract(Money other)
    {
        EnsureSameCurrency(other);

        return new Money(
            Amount - other.Amount,
            Currency);
    }

    public bool IsPositive => Amount > 0m;

    public bool IsNegative => Amount < 0m;

    public bool IsZero => Amount == 0m;

    private void EnsureSameCurrency(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (Currency != other.Currency)
        {
            throw new DomainException(
                "Money operations require matching currencies.");
        }
    }
}
