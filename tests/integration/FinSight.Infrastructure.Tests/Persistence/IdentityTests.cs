
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace FinSight.Infrastructure.Tests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityTests : IntegrationTestBase
{
    public IdentityTests(PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task User_ShouldBePersistedAndRetrieved()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedUser = await readContext.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == user.Id);

        // Assert
        Assert.Equal(user.Id, persistedUser.Id);
        Assert.Equal(user.Email, persistedUser.Email);
        Assert.Equal(user.UserName, persistedUser.UserName);
        Assert.True(persistedUser.EmailConfirmed);
    }

    [Fact]
    public async Task User_ShouldPreserveUtcCreationDate()
    {
        // Arrange
        var user = TestDataFactory.CreateUser();

        await using (var context = CreateDbContext())
        {
            context.Users.Add(user);

            await context.SaveChangesAsync();
        }

        // Act
        await using var readContext = CreateDbContext();

        var persistedUser = await readContext.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == user.Id);

        // Assert
        Assert.Equal(
            DateTimeKind.Utc,
            persistedUser.CreatedAtUtc.Kind);

        Assert.InRange(
            (persistedUser.CreatedAtUtc - user.CreatedAtUtc).Duration(),
            TimeSpan.Zero,
            TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task User_ShouldRejectDuplicateNormalizedUserName()
    {
        // Arrange
        var firstUser = TestDataFactory.CreateUser();
        var secondUser = TestDataFactory.CreateUser();

        secondUser.UserName = firstUser.UserName;
        secondUser.NormalizedUserName =
            firstUser.NormalizedUserName;

        await using (var context = CreateDbContext())
        {
            context.Users.Add(firstUser);

            await context.SaveChangesAsync();
        }

        await using var writeContext = CreateDbContext();

        writeContext.Users.Add(secondUser);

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
            "UserNameIndex",
            postgresException.ConstraintName);
    }
}
