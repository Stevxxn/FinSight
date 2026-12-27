
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Identity;

namespace FinSight.Infrastructure.Tests.Helpers;

internal static class TestDataFactory
{
    public static ApplicationUser CreateUser()
    {
        var id = Guid.NewGuid();
        var email = $"user-{id:N}@example.test";

        return new ApplicationUser
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };
    }

    public static Account CreateAccount(
        Guid userId,
        string name = "Test Account",
        AccountType type = AccountType.Bank,
        decimal openingBalance = 100m)
    {
        return new Account(
            userId,
            name,
            type,
            openingBalance);
    }

    public static Category CreateCategory(
        Guid userId,
        string name = "Test Category",
        CategoryType type = CategoryType.Expense)
    {
        return new Category(
            userId,
            name,
            type);
    }
}
