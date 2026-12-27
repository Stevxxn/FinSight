
using FinSight.Domain.Entities;
using FinSight.Domain.Enums;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class CategoryPersistenceTests : IntegrationTestBase
{
    public CategoryPersistenceTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task Category_ShouldBePersistedAndRetrieved()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        var category = TestDataFactory.CreateCategory(
            user.Id,
            "Groceries",
            CategoryType.Expense);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Categories.Add(category);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedCategory = await readContext.Categories
            .AsNoTracking()
            .SingleAsync(item => item.Id == category.Id);

        // Assert
        Assert.Equal(category.Id, persistedCategory.Id);
        Assert.Equal(user.Id, persistedCategory.UserId);
        Assert.Equal("Groceries", persistedCategory.Name);
        Assert.Equal(CategoryType.Expense, persistedCategory.Type);
        Assert.False(persistedCategory.IsSystem);
        Assert.True(persistedCategory.IsActive);
    }

    [Fact]
    public async Task Category_ShouldPreserveSystemFlag()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        var category = new Category(
            user.Id,
            "Salary",
            CategoryType.Income,
            isSystem: true);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Categories.Add(category);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedCategory = await readContext.Categories
            .AsNoTracking()
            .SingleAsync(item => item.Id == category.Id);

        // Assert
        Assert.True(persistedCategory.IsSystem);
        Assert.Equal(
            CategoryType.Income,
            persistedCategory.Type);
    }

    [Fact]
    public async Task Category_ShouldPersistUpdates()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();
        var category = TestDataFactory.CreateCategory(user.Id);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Categories.Add(category);

            await context.SaveChangesAsync();
        }

        // Act
        await using (var updateContext = CreateDbContext())
        {
            var storedCategory = await updateContext.Categories
                .SingleAsync(item => item.Id == category.Id);

            storedCategory.Rename("Updated Category");
            storedCategory.Deactivate();

            await updateContext.SaveChangesAsync();
        }

        // Assert
        await using var readContext = CreateDbContext();

        var persistedCategory = await readContext.Categories
            .AsNoTracking()
            .SingleAsync(item => item.Id == category.Id);

        Assert.Equal(
            "Updated Category",
            persistedCategory.Name);

        Assert.False(persistedCategory.IsActive);
        Assert.NotNull(persistedCategory.UpdatedAtUtc);
    }

    [Fact]
    public async Task Category_ShouldRejectInvalidType()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();
        var category = TestDataFactory.CreateCategory(user.Id);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);
            context.Categories.Add(category);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        // Act
        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                () => writeContext.Database
                    .ExecuteSqlInterpolatedAsync(
                        $"""
                        UPDATE categories
                        SET type = 999
                        WHERE id = {category.Id}
                        """));

        // Assert
        Assert.Equal(
            PostgresErrorCodes.CheckViolation,
            exception.SqlState);

        Assert.Equal(
            "ck_categories_type",
            exception.ConstraintName);

        await using var readContext = CreateDbContext();

        var persistedCategory = await readContext.Categories
            .AsNoTracking()
            .SingleAsync(item => item.Id == category.Id);

        Assert.Equal(
            CategoryType.Expense,
            persistedCategory.Type);
    }
}
