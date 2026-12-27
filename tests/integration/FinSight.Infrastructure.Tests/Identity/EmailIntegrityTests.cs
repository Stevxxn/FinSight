
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class EmailIntegrityTests
    : IdentityIntegrationTestBase
{
    public EmailIntegrityTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private static ApplicationUser CreateDatabaseUser(
        string email)
    {
        var id = Guid.NewGuid();
        var userName = $"user-{id:N}";

        return new ApplicationUser
        {
            Id = id,
            UserName = userName,
            NormalizedUserName = userName.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            SecurityStamp = Guid.NewGuid().ToString(),
            ConcurrencyStamp = Guid.NewGuid().ToString(),
            EmailConfirmed = false,
            LockoutEnabled = true
        };
    }

    [Fact]
    public async Task Database_ShouldHaveUniqueEmailIndex()
    {
        await using var context = CreateDbContext();

        var isUnique = await context.Database
            .SqlQueryRaw<bool>(
                """
                SELECT EXISTS (
                    SELECT 1
                    FROM pg_index AS i
                    INNER JOIN pg_class AS idx
                        ON idx.oid = i.indexrelid
                    INNER JOIN pg_class AS tbl
                        ON tbl.oid = i.indrelid
                    INNER JOIN pg_namespace AS ns
                        ON ns.oid = tbl.relnamespace
                    WHERE ns.nspname = 'public'
                        AND tbl.relname = 'users'
                        AND idx.relname = 'EmailIndex'
                        AND i.indisunique
                        AND i.indisvalid
                        AND i.indpred IS NULL
                        AND i.indnkeyatts = 1
                        AND pg_get_indexdef(
                            i.indexrelid, 1, true
                        ) = '"NormalizedEmail"'
                ) AS "Value"
                """)
            .SingleAsync();

        Assert.True(isUnique);
    }

    [Fact]
    public async Task Database_ShouldRejectDuplicateNormalizedEmail()
    {
        var firstUser = CreateDatabaseUser(
            "duplicate@example.test");

        var secondUser = CreateDatabaseUser(
            "DUPLICATE@example.test");

        Assert.NotEqual(
            firstUser.NormalizedUserName,
            secondUser.NormalizedUserName);

        Assert.Equal(
            firstUser.NormalizedEmail,
            secondUser.NormalizedEmail);

        await using (var context = CreateDbContext())
        {
            context.Users.Add(firstUser);

            await context.SaveChangesAsync();
        }

        await using (var context = CreateDbContext())
        {
            context.Users.Add(secondUser);

            var exception =
                await Assert.ThrowsAsync<DbUpdateException>(
                    () => context.SaveChangesAsync());

            var postgresException =
                Assert.IsType<PostgresException>(
                    exception.InnerException);

            Assert.Equal(
                PostgresErrorCodes.UniqueViolation,
                postgresException.SqlState);

            Assert.Equal(
                "EmailIndex",
                postgresException.ConstraintName);
        }

        await using var verificationContext =
            CreateDbContext();

        Assert.Equal(
            1,
            await verificationContext.Users.CountAsync());
    }

    [Fact]
    public async Task Database_ShouldAcceptDifferentNormalizedEmails()
    {
        var firstUser = CreateDatabaseUser(
            "first@example.test");

        var secondUser = CreateDatabaseUser(
            "second@example.test");

        await using (var context = CreateDbContext())
        {
            context.Users.AddRange(
                firstUser,
                secondUser);

            await context.SaveChangesAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var users = await verificationContext.Users
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal(2, users.Count);

        Assert.Contains(
            users,
            user => user.Id == firstUser.Id);

        Assert.Contains(
            users,
            user => user.Id == secondUser.Id);
    }

    [Fact]
    public async Task ConcurrentInserts_ShouldAllowOnlyOneDuplicateEmail()
    {
        var firstUser = CreateDatabaseUser(
            "concurrent@example.test");

        var secondUser = CreateDatabaseUser(
            "CONCURRENT@example.test");

        var startSignal = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> TryInsertAsync(
            ApplicationUser user)
        {
            await using var context = CreateDbContext();

            context.Users.Add(user);

            await startSignal.Task;

            try
            {
                await context.SaveChangesAsync();

                return true;
            }
            catch (DbUpdateException exception)
                when (
                    exception.InnerException
                        is PostgresException postgresException
                    && postgresException.SqlState
                        == PostgresErrorCodes.UniqueViolation
                    && postgresException.ConstraintName
                        == "EmailIndex")
            {
                return false;
            }
        }

        var firstTask = TryInsertAsync(firstUser);
        var secondTask = TryInsertAsync(secondUser);

        startSignal.SetResult(true);

        var results = await Task.WhenAll(
            firstTask,
            secondTask);

        Assert.Single(results, result => result);

        Assert.Single(results, result => !result);

        await using var verificationContext =
            CreateDbContext();

        var persistedUsers =
            await verificationContext.Users
                .AsNoTracking()
                .Where(user =>
                    user.NormalizedEmail
                        == firstUser.NormalizedEmail)
                .ToListAsync();

        Assert.Single(persistedUsers);
    }
}
