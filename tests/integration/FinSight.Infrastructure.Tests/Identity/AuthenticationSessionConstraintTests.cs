
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthenticationSessionConstraintTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    public AuthenticationSessionConstraintTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    // ==================================================
    // Test data helpers
    // ==================================================

    private async Task<AuthenticationSession> CreateSessionAsync()
    {
        var userId = Guid.NewGuid();
        var email = $"user-{userId:N}@example.test";

        var user = new ApplicationUser
        {
            Id = userId,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            ConcurrencyStamp = Guid.NewGuid().ToString("N")
        };

        var session = new AuthenticationSession(
            userId,
            CreatedAtUtc);

        await using var context = CreateDbContext();

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);

        await context.SaveChangesAsync();

        return session;
    }

    private async Task AssertConstraintViolationAsync(
        string sql,
        string expectedConstraint)
    {
        var session = await CreateSessionAsync();

        await using (var context = CreateDbContext())
        {
            var exception =
                await Assert.ThrowsAsync<PostgresException>(
                    async () =>
                    {
                        await context.Database.ExecuteSqlRawAsync(
                            sql,
                            session.Id);
                    });

            Assert.Equal(
                PostgresErrorCodes.CheckViolation,
                exception.SqlState);

            Assert.Equal(
                expectedConstraint,
                exception.ConstraintName);
        }

        // Verify that the rejected SQL statement did not
        // modify the original session.

        await using var verificationContext =
            CreateDbContext();

        var persisted =
            await verificationContext.AuthenticationSessions
                .AsNoTracking()
                .SingleAsync(item => item.Id == session.Id);

        Assert.Equal(
            session.CreatedAtUtc,
            persisted.CreatedAtUtc);

        Assert.Equal(
            session.ExpiresAtUtc,
            persisted.ExpiresAtUtc);

        Assert.Equal(
            session.LastActivityAtUtc,
            persisted.LastActivityAtUtc);

        Assert.Null(persisted.RevokedAtUtc);
        Assert.Null(persisted.RevocationReason);
    }

    // ==================================================
    // Absolute expiration constraints
    // ==================================================

    [Theory]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET expires_at_utc = created_at_utc + interval '29 days' " +
        "WHERE id = {0}")]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET expires_at_utc = created_at_utc + interval '31 days' " +
        "WHERE id = {0}")]
    public async Task Database_ShouldRejectInvalidSessionExpiration(
        string sql)
    {
        await AssertConstraintViolationAsync(
            sql,
            "ck_auth_sessions_expiration");
    }

    // ==================================================
    // Session activity constraints
    // ==================================================

    [Theory]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET last_activity_at_utc = created_at_utc - interval '1 second' " +
        "WHERE id = {0}")]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET last_activity_at_utc = expires_at_utc " +
        "WHERE id = {0}")]
    public async Task Database_ShouldRejectInvalidSessionActivity(
        string sql)
    {
        await AssertConstraintViolationAsync(
            sql,
            "ck_auth_sessions_activity");
    }

    // ==================================================
    // Session revocation constraints
    // ==================================================

    [Theory]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET revoked_at_utc = created_at_utc, " +
        "revocation_reason = NULL " +
        "WHERE id = {0}")]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET revoked_at_utc = NULL, " +
        "revocation_reason = 1 " +
        "WHERE id = {0}")]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET revoked_at_utc = created_at_utc, " +
        "revocation_reason = 999 " +
        "WHERE id = {0}")]
    [InlineData(
        "UPDATE auth_sessions " +
        "SET revoked_at_utc = last_activity_at_utc - interval '1 second', " +
        "revocation_reason = 1 " +
        "WHERE id = {0}")]
    public async Task Database_ShouldRejectInvalidSessionRevocation(
        string sql)
    {
        await AssertConstraintViolationAsync(
            sql,
            "ck_auth_sessions_revocation");
    }

    // ==================================================
    // Finite timestamp constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectInfiniteRevocationTimestamp()
    {
        const string sql =
            "UPDATE auth_sessions " +
            "SET revoked_at_utc = 'infinity'::timestamptz, " +
            "revocation_reason = 1 " +
            "WHERE id = {0}";

        await AssertConstraintViolationAsync(
            sql,
            "ck_auth_sessions_finite_dates");
    }

    // ==================================================
    // Foreign key constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectSessionForNonexistentUser()
    {
        var nonexistentUserId = Guid.NewGuid();

        var session = new AuthenticationSession(
            nonexistentUserId,
            CreatedAtUtc);

        await using (var context = CreateDbContext())
        {
            context.AuthenticationSessions.Add(session);

            var exception =
                await Assert.ThrowsAsync<DbUpdateException>(
                    async () =>
                    {
                        await context.SaveChangesAsync();
                    });

            var postgresException =
                Assert.IsType<PostgresException>(
                    exception.InnerException);

            Assert.Equal(
                PostgresErrorCodes.ForeignKeyViolation,
                postgresException.SqlState);
        }

        await using var verificationContext =
            CreateDbContext();

        Assert.False(
            await verificationContext.AuthenticationSessions
                .AnyAsync(item => item.Id == session.Id));
    }

    [Fact]
    public async Task Database_ShouldRestrictDeletionOfUserWithSessions()
    {
        var session = await CreateSessionAsync();

        await using (var context = CreateDbContext())
        {
            var exception =
                await Assert.ThrowsAsync<PostgresException>(
                    async () =>
                    {
                        await context.Database
                            .ExecuteSqlInterpolatedAsync(
                                $"DELETE FROM users WHERE \"Id\" = {session.UserId}");
                    });

            Assert.Equal(
                PostgresErrorCodes.RestrictViolation,
                exception.SqlState);
        }

        await using var verificationContext =
            CreateDbContext();

        Assert.True(
            await verificationContext.Users
                .AnyAsync(item => item.Id == session.UserId));

        Assert.True(
            await verificationContext.AuthenticationSessions
                .AnyAsync(item => item.Id == session.Id));
    }

    // ==================================================
    // Primary key constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectDuplicateSessionIdentifier()
    {
        var session = await CreateSessionAsync();

        const string sql = """
            INSERT INTO auth_sessions (
                id,
                user_id,
                created_at_utc,
                expires_at_utc,
                last_activity_at_utc,
                revoked_at_utc,
                revocation_reason,
                ip_address,
                user_agent
            )
            SELECT
                id,
                user_id,
                created_at_utc,
                expires_at_utc,
                last_activity_at_utc,
                revoked_at_utc,
                revocation_reason,
                ip_address,
                user_agent
            FROM auth_sessions
            WHERE id = {0}
            """;

        await using (var context = CreateDbContext())
        {
            var exception =
                await Assert.ThrowsAsync<PostgresException>(
                    async () =>
                    {
                        await context.Database.ExecuteSqlRawAsync(
                            sql,
                            session.Id);
                    });

            Assert.Equal(
                PostgresErrorCodes.UniqueViolation,
                exception.SqlState);
        }

        await using var verificationContext =
            CreateDbContext();

        var count =
            await verificationContext.AuthenticationSessions
                .CountAsync(item => item.Id == session.Id);

        Assert.Equal(1, count);
    }
}
