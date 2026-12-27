
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class TransferTests
{
    private readonly Guid _userId = Guid.NewGuid();

    private readonly DateOnly _date = new(2027, 1, 15);

    private Account CreateSource()
    {
        return new Account(
            _userId, "Bank", AccountType.Bank, 800m);
    }

    private Account CreateTarget()
    {
        return new Account(
            _userId, "Savings", AccountType.Savings, 100m);
    }

    [Fact]
    public void Constructor_ValidData_CreatesTransfer()
    {
        var source = CreateSource();
        var target = CreateTarget();

        var transfer = new Transfer(
            source, target, 200m, "Savings", _date);

        Assert.NotEqual(Guid.Empty, transfer.Id);
        Assert.Equal(source.Id, transfer.SourceAccountId);
        Assert.Equal(target.Id, transfer.TargetAccountId);
        Assert.Equal(200m, transfer.Amount);
        Assert.Equal(_date, transfer.TransferDate);
        Assert.Equal("Savings", transfer.Description);
    }

    [Fact]
    public void Constructor_ValidTransfer_CreatesTwoTransactions()
    {
        var transfer = new Transfer(
            CreateSource(), CreateTarget(),
            200m, "Savings", _date);

        Assert.Equal(2, transfer.Transactions.Count);
    }

    [Fact]
    public void Constructor_ValidTransfer_CreatesCorrectMovements()
    {
        var source = CreateSource();
        var target = CreateTarget();

        var transfer = new Transfer(
            source, target, 200m, "Savings", _date);

        var outgoing = Assert.Single(
            transfer.Transactions,
            t => t.Type == TransactionType.TransferOut);

        var incoming = Assert.Single(
            transfer.Transactions,
            t => t.Type == TransactionType.TransferIn);

        Assert.Equal(source.Id, outgoing.AccountId);
        Assert.Equal(target.Id, incoming.AccountId);

        Assert.Equal(-200m, outgoing.GetSignedAmount());
        Assert.Equal(200m, incoming.GetSignedAmount());

        Assert.Equal(transfer.Id, outgoing.TransferId);
        Assert.Equal(transfer.Id, incoming.TransferId);

        Assert.Null(outgoing.CategoryId);
        Assert.Null(incoming.CategoryId);
    }

    [Fact]
    public void Constructor_ValidTransfer_PreservesTotalBalance()
    {
        var source = CreateSource();
        var target = CreateTarget();

        var transfer = new Transfer(
            source, target, 200m, "Savings", _date);

        decimal initialBalance =
            source.OpeningBalance + target.OpeningBalance;

        decimal finalBalance = initialBalance
            + transfer.Transactions.Sum(
                t => t.GetSignedAmount());

        Assert.Equal(initialBalance, finalBalance);
    }

    [Fact]
    public void Constructor_SameAccount_ThrowsException()
    {
        var account = CreateSource();

        Assert.Throws<DomainException>(() =>
            new Transfer(
                account, account, 100m, "Test", _date));
    }

    [Fact]
    public void Constructor_DifferentOwners_ThrowsException()
    {
        var target = new Account(
            Guid.NewGuid(), "Savings", AccountType.Savings);

        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateSource(), target, 100m, "Test", _date));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Constructor_InactiveAccount_ThrowsException(
        bool deactivateSource)
    {
        var source = CreateSource();
        var target = CreateTarget();

        if (deactivateSource)
        {
            source.Deactivate();
        }
        else
        {
            target.Deactivate();
        }

        Assert.Throws<DomainException>(() =>
            new Transfer(
                source, target, 100m, "Test", _date));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Constructor_InvalidAmount_ThrowsException(
        int amount)
    {
        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateSource(), CreateTarget(),
                amount, "Test", _date));
    }

    [Fact]
    public void Constructor_ExcessivePrecision_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateSource(), CreateTarget(),
                10.123m, "Test", _date));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_InvalidDescription_ThrowsException(
        string description)
    {
        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateSource(), CreateTarget(),
                100m, description, _date));
    }

    [Fact]
    public void Constructor_DescriptionTooLong_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateSource(), CreateTarget(),
                100m, new string('A', 251), _date));
    }

    [Fact]
    public void Constructor_DefaultDate_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Transfer(
                CreateSource(), CreateTarget(),
                100m, "Test", default));
    }

    [Fact]
    public void Constructor_InsufficientOpeningBalance_IsAllowed()
    {
        var transfer = new Transfer(
            CreateSource(), CreateTarget(),
            1000m, "Savings", _date);

        Assert.Equal(1000m, transfer.Amount);
        Assert.Equal(2, transfer.Transactions.Count);
    }
}
