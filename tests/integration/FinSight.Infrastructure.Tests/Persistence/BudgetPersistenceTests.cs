
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class BudgetPersistenceTests : IntegrationTestBase
{
    public BudgetPersistenceTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<Category> CreateCategoryAsync()
    {
        var user = TestDataFactory.CreateUser();

        var category = TestDataFactory.CreateCategory(
            user.Id,
            "Groceries",
            CategoryType.Expense);

        await using var context = CreateDbContext();

        context.Users.Add(user);
        context.Categories.Add(category);

        await context.SaveChangesAsync();

        return category;
    }

    [Fact]
    public async Task Budget_ShouldBePersistedAndRetrieved()
    {
        // Arrange
        var category = await CreateCategoryAsync();

        var budget = new Budget(
            category,
            350.75m,
            12,
            2026);

        await using (var context = CreateDbContext())
        {
            context.Budgets.Add(budget);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Budgets
            .AsNoTracking()
            .SingleAsync(item => item.Id == budget.Id);

        // Assert
        Assert.Equal(budget.Id, persisted.Id);
        Assert.Equal(category.Id, persisted.CategoryId);
        Assert.Equal(350.75m, persisted.Amount);
        Assert.Equal(12, persisted.Month);
        Assert.Equal(2026, persisted.Year);

        Assert.Equal(
            new DateOnly(2026, 12, 1),
            persisted.GetPeriod().StartDate);

        Assert.Equal(
            new DateOnly(2026, 12, 31),
            persisted.GetPeriod().EndDate);
    }

    [Fact]
    public async Task Budget_ShouldPersistAmountUpdates()
    {
        // Arrange
        var category = await CreateCategoryAsync();

        var budget = new Budget(
            category,
            300m,
            12,
            2026);

        await using (var context = CreateDbContext())
        {
            context.Budgets.Add(budget);

            await context.SaveChangesAsync();
        }

        // Act
        await using (var updateContext = CreateDbContext())
        {
            var storedBudget = await updateContext.Budgets
                .SingleAsync(item => item.Id == budget.Id);

            storedBudget.UpdateAmount(450.50m);

            await updateContext.SaveChangesAsync();
        }

        // Assert
        await using var readContext = CreateDbContext();

        var persisted = await readContext.Budgets
            .AsNoTracking()
            .SingleAsync(item => item.Id == budget.Id);

        Assert.Equal(450.50m, persisted.Amount);
        Assert.NotNull(persisted.UpdatedAtUtc);
    }

    [Fact]
    public async Task Budget_ShouldRejectDuplicateMonthlyBudget()
    {
        // Arrange
        var category = await CreateCategoryAsync();

        var firstBudget = new Budget(
            category,
            300m,
            12,
            2026);

        var duplicateBudget = new Budget(
            category,
            500m,
            12,
            2026);

        await using (var context = CreateDbContext())
        {
            context.Budgets.Add(firstBudget);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        writeContext.Budgets.Add(duplicateBudget);

        // Act
        var exception =
            await Assert.ThrowsAsync<DbUpdateException>(
                () => writeContext.SaveChangesAsync());

        // Assert
        var postgresException =
            Assert.IsType<PostgresException>(
                exception.InnerException);

        Assert.Equal(
            PostgresErrorCodes.UniqueViolation,
            postgresException.SqlState);

        Assert.Equal(
            "ux_budgets_category_id_year_month",
            postgresException.ConstraintName);

        await using var readContext = CreateDbContext();

        Assert.Equal(
            1,
            await readContext.Budgets.CountAsync());
    }

    [Fact]
    public async Task Budget_ShouldAllowDifferentMonthlyPeriods()
    {
        // Arrange
        var category = await CreateCategoryAsync();

        var december = new Budget(
            category,
            300m,
            12,
            2026);

        var january = new Budget(
            category,
            400m,
            1,
            2027);

        var nextDecember = new Budget(
            category,
            500m,
            12,
            2027);

        await using (var context = CreateDbContext())
        {
            context.Budgets.AddRange(
                december,
                january,
                nextDecember);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var budgets = await readContext.Budgets
            .AsNoTracking()
            .Where(item => item.CategoryId == category.Id)
            .OrderBy(item => item.Year)
            .ThenBy(item => item.Month)
            .ToListAsync();

        // Assert
        Assert.Equal(3, budgets.Count);

        Assert.Equal(december.Id, budgets[0].Id);
        Assert.Equal(january.Id, budgets[1].Id);
        Assert.Equal(nextDecember.Id, budgets[2].Id);
    }
}
