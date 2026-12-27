
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Domain.Exceptions;
using Xunit;

namespace FinSight.Domain.Tests.Entities;

public sealed class AccountTests
{
    private readonly Guid _userId = Guid.NewGuid();

    [Fact]
    public void Constructor_ValidData_CreatesAccount()
    {
        var account = new Account(
            _userId,
            "Personal Bank",
            AccountType.Bank,
            100m);

        Assert.NotEqual(Guid.Empty, account.Id);
        Assert.Equal(_userId, account.UserId);
        Assert.Equal("Personal Bank", account.Name);
        Assert.Equal(AccountType.Bank, account.Type);
        Assert.Equal(100m, account.OpeningBalance);
        Assert.Equal("USD", account.Currency);
        Assert.True(account.IsActive);
        Assert.Null(account.UpdatedAtUtc);
        Assert.Equal(
            DateTimeKind.Utc,
            account.CreatedAtUtc.Kind);
    }

    [Fact]
    public void Constructor_NegativeBalance_IsAllowed()
    {
        var account = new Account(
            _userId,
            "Personal Bank",
            AccountType.Bank,
            -100m);

        Assert.Equal(-100m, account.OpeningBalance);
    }

    [Fact]
    public void Constructor_EmptyUserId_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Account(
                Guid.Empty,
                "Cash",
                AccountType.Cash));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Constructor_InvalidName_ThrowsException(
        string name)
    {
        Assert.Throws<DomainException>(() =>
            new Account(
                _userId,
                name,
                AccountType.Cash));
    }

    [Fact]
    public void Constructor_NameTooLong_ThrowsException()
    {
        string name = new string('A', 101);

        Assert.Throws<DomainException>(() =>
            new Account(
                _userId,
                name,
                AccountType.Cash));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void Constructor_InvalidAccountType_ThrowsException(
        int type)
    {
        Assert.Throws<DomainException>(() =>
            new Account(
                _userId,
                "Cash",
                (AccountType)type));
    }

    [Fact]
    public void Constructor_ExcessivePrecision_ThrowsException()
    {
        Assert.Throws<DomainException>(() =>
            new Account(
                _userId,
                "Cash",
                AccountType.Cash,
                10.123m));
    }

    [Fact]
    public void Constructor_NameWithSpaces_TrimsName()
    {
        var account = new Account(
            _userId,
            "  Personal Bank  ",
            AccountType.Bank);

        Assert.Equal("Personal Bank", account.Name);
    }

    [Fact]
    public void Rename_ValidName_UpdatesAccount()
    {
        var account = new Account(
            _userId,
            "Old Name",
            AccountType.Bank);

        account.Rename("New Name");

        Assert.Equal("New Name", account.Name);
        Assert.NotNull(account.UpdatedAtUtc);
    }

    [Fact]
    public void Rename_InvalidName_ThrowsException()
    {
        var account = new Account(
            _userId,
            "Personal Bank",
            AccountType.Bank);

        Assert.Throws<DomainException>(
            () => account.Rename(""));

        Assert.Equal("Personal Bank", account.Name);
    }

    [Fact]
    public void Deactivate_ActiveAccount_DeactivatesAccount()
    {
        var account = new Account(
            _userId,
            "Cash",
            AccountType.Cash);

        account.Deactivate();

        Assert.False(account.IsActive);
        Assert.NotNull(account.UpdatedAtUtc);
    }

    [Fact]
    public void Activate_InactiveAccount_ActivatesAccount()
    {
        var account = new Account(
            _userId,
            "Cash",
            AccountType.Cash);

        account.Deactivate();
        account.Activate();

        Assert.True(account.IsActive);
    }

    [Fact]
    public void Activate_ActiveAccount_DoesNotModifyTimestamp()
    {
        var account = new Account(
            _userId,
            "Cash",
            AccountType.Cash);

        account.Activate();

        Assert.Null(account.UpdatedAtUtc);
    }

    [Fact]
    public void Deactivate_InactiveAccount_DoesNotModifyTimestamp()
    {
        var account = new Account(
            _userId,
            "Cash",
            AccountType.Cash);

        account.Deactivate();

        var previousTimestamp = account.UpdatedAtUtc;

        account.Deactivate();

        Assert.Equal(
            previousTimestamp,
            account.UpdatedAtUtc);
    }
}
