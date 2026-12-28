
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class RefreshTokenConstraintTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly RefreshTokenGenerator _generator = new();

    public RefreshTokenConstraintTests(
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

    private async Task<RefreshToken> CreateTokenAsync(
        AuthenticationSession session,
        DateTime? createdAtUtc = null)
    {
        var token = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            createdAtUtc ?? CreatedAtUtc);

        await using var context = CreateDbContext();

        context.RefreshTokens.Add(token);

        await context.SaveChangesAsync();

        return token;
    }

    private async Task<RefreshToken> ReadTokenAsync(
        Guid tokenId)
    {
        await using var context = CreateDbContext();

        return await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == tokenId);
    }

    private async Task<PostgresException> AssertSqlViolationAsync(
        string sql,
        string expectedSqlState,
        params object[] parameters)
    {
        await using var context = CreateDbContext();

        var exception =
            await Assert.ThrowsAsync<PostgresException>(
                async () =>
                {
                    await context.Database.ExecuteSqlRawAsync(
                        sql,
                        parameters);
                });

        Assert.Equal(
            expectedSqlState,
            exception.SqlState);

        return exception;
    }

    private async Task AssertTokenUnchangedAsync(
        RefreshToken original)
    {
        var persisted = await ReadTokenAsync(original.Id);

        Assert.Equal(original.Id, persisted.Id);
        Assert.Equal(original.SessionId, persisted.SessionId);
        Assert.Equal(original.TokenHash, persisted.TokenHash);
        Assert.Equal(original.CreatedAtUtc, persisted.CreatedAtUtc);
        Assert.Equal(original.ExpiresAtUtc, persisted.ExpiresAtUtc);
        Assert.Equal(original.ConsumedAtUtc, persisted.ConsumedAtUtc);
        Assert.Equal(original.RevokedAtUtc, persisted.RevokedAtUtc);
        Assert.Equal(original.ReplacedByTokenId, persisted.ReplacedByTokenId);
    }

    private async Task AssertCheckViolationAsync(
        string sql,
        string expectedConstraint)
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.CheckViolation,
            token.Id);

        Assert.Equal(
            expectedConstraint,
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(token);
    }

    // ==================================================
    // Token hash constraints
    // ==================================================

    [Theory]
    [InlineData('a', 63)]
    [InlineData('A', 64)]
    [InlineData('g', 64)]
    public async Task Database_ShouldRejectInvalidTokenHash(
        char character,
        int length)
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        var invalidHash = new string(character, length);

        const string sql = """
            UPDATE refresh_tokens
            SET token_hash = {0}
            WHERE id = {1}
            """;

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.CheckViolation,
            invalidHash,
            token.Id);

        Assert.Equal(
            "ck_refresh_tokens_hash",
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(token);
    }

    // ==================================================
    // Token expiration constraints
    // ==================================================

    [Theory]
    [InlineData(
        "UPDATE refresh_tokens " +
        "SET expires_at_utc = created_at_utc " +
        "WHERE id = {0}")]
    [InlineData(
        "UPDATE refresh_tokens " +
        "SET expires_at_utc = created_at_utc + interval '8 days' " +
        "WHERE id = {0}")]
    public async Task Database_ShouldRejectInvalidTokenExpiration(
        string sql)
    {
        await AssertCheckViolationAsync(
            sql,
            "ck_refresh_tokens_expiration");
    }

    // ==================================================
    // Token consumption constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectConsumptionWithoutReplacement()
    {
        const string sql = """
            UPDATE refresh_tokens
            SET consumed_at_utc = created_at_utc
            WHERE id = {0}
            """;

        await AssertCheckViolationAsync(
            sql,
            "ck_refresh_tokens_consumption");
    }

    [Fact]
    public async Task Database_ShouldRejectReplacementWithoutConsumption()
    {
        var session = await CreateSessionAsync();

        var original = await CreateTokenAsync(session);

        var replacement = await CreateTokenAsync(
            session,
            CreatedAtUtc.AddMinutes(15));

        const string sql = """
            UPDATE refresh_tokens
            SET replaced_by_token_id = {0}
            WHERE id = {1}
            """;

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.CheckViolation,
            replacement.Id,
            original.Id);

        Assert.Equal(
            "ck_refresh_tokens_consumption",
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(original);
    }

    [Fact]
    public async Task Database_ShouldRejectTokenReplacingItself()
    {
        const string sql = """
            UPDATE refresh_tokens
            SET consumed_at_utc = created_at_utc,
                replaced_by_token_id = id
            WHERE id = {0}
            """;

        await AssertCheckViolationAsync(
            sql,
            "ck_refresh_tokens_consumption");
    }

    [Fact]
    public async Task Database_ShouldRejectConsumptionAtExpiration()
    {
        var session = await CreateSessionAsync();

        var original = await CreateTokenAsync(session);

        var replacement = await CreateTokenAsync(
            session,
            original.ExpiresAtUtc);

        const string sql = """
            UPDATE refresh_tokens
            SET consumed_at_utc = expires_at_utc,
                replaced_by_token_id = {0}
            WHERE id = {1}
            """;

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.CheckViolation,
            replacement.Id,
            original.Id);

        Assert.Equal(
            "ck_refresh_tokens_consumption",
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(original);
    }

    // ==================================================
    // Token revocation constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectRevocationBeforeCreation()
    {
        const string sql = """
            UPDATE refresh_tokens
            SET revoked_at_utc =
                created_at_utc - interval '1 second'
            WHERE id = {0}
            """;

        await AssertCheckViolationAsync(
            sql,
            "ck_refresh_tokens_revocation");
    }

    [Fact]
    public async Task Database_ShouldRejectRevocationBeforeConsumption()
    {
        var session = await CreateSessionAsync();

        var original = await CreateTokenAsync(session);

        var consumedAt = CreatedAtUtc.AddMinutes(15);

        var replacement = await CreateTokenAsync(
            session,
            consumedAt);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.RefreshTokens
                .SingleAsync(item => item.Id == original.Id);

            tracked.Consume(replacement, consumedAt);

            await context.SaveChangesAsync();
        }

        var consumed = await ReadTokenAsync(original.Id);

        const string sql = """
            UPDATE refresh_tokens
            SET revoked_at_utc =
                consumed_at_utc - interval '1 second'
            WHERE id = {0}
            """;

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.CheckViolation,
            original.Id);

        Assert.Equal(
            "ck_refresh_tokens_revocation",
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(consumed);
    }

    // ==================================================
    // Finite timestamp constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectInfiniteRevocationTimestamp()
    {
        const string sql = """
            UPDATE refresh_tokens
            SET revoked_at_utc = 'infinity'::timestamptz
            WHERE id = {0}
            """;

        await AssertCheckViolationAsync(
            sql,
            "ck_refresh_tokens_finite_dates");
    }

    // ==================================================
    // Unique token hash constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectDuplicateTokenHash()
    {
        var firstSession = await CreateSessionAsync();
        var secondSession = await CreateSessionAsync();

        var firstToken = await CreateTokenAsync(firstSession);
        var secondToken = await CreateTokenAsync(secondSession);

        const string sql = """
            UPDATE refresh_tokens
            SET token_hash = {0}
            WHERE id = {1}
            """;

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.UniqueViolation,
            firstToken.TokenHash,
            secondToken.Id);

        Assert.Equal(
            "ux_refresh_tokens_hash",
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(firstToken);
        await AssertTokenUnchangedAsync(secondToken);
    }

    // ==================================================
    // Foreign key constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectNonexistentSession()
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        const string sql = """
            UPDATE refresh_tokens
            SET session_id = {0}
            WHERE id = {1}
            """;

        await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.ForeignKeyViolation,
            Guid.NewGuid(),
            token.Id);

        await AssertTokenUnchangedAsync(token);
    }

    [Fact]
    public async Task Database_ShouldRejectNonexistentReplacement()
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        const string sql = """
            UPDATE refresh_tokens
            SET consumed_at_utc =
                    created_at_utc + interval '15 minutes',
                replaced_by_token_id = {0}
            WHERE id = {1}
            """;

        await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.ForeignKeyViolation,
            Guid.NewGuid(),
            token.Id);

        await AssertTokenUnchangedAsync(token);
    }

    [Fact]
    public async Task Database_ShouldRejectReplacementFromAnotherSession()
    {
        var firstSession = await CreateSessionAsync();
        var secondSession = await CreateSessionAsync();

        var original = await CreateTokenAsync(firstSession);

        var replacement = await CreateTokenAsync(
            secondSession,
            CreatedAtUtc.AddMinutes(15));

        const string sql = """
            UPDATE refresh_tokens
            SET consumed_at_utc =
                    created_at_utc + interval '15 minutes',
                replaced_by_token_id = {0}
            WHERE id = {1}
            """;

        await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.ForeignKeyViolation,
            replacement.Id,
            original.Id);

        await AssertTokenUnchangedAsync(original);
        await AssertTokenUnchangedAsync(replacement);
    }

    // ==================================================
    // Unique replacement constraints
    // ==================================================

    [Fact]
    public async Task Database_ShouldRejectSharedReplacementToken()
    {
        var session = await CreateSessionAsync();

        var first = await CreateTokenAsync(session);
        var second = await CreateTokenAsync(session);

        var consumedAt = CreatedAtUtc.AddMinutes(15);

        var replacement = await CreateTokenAsync(
            session,
            consumedAt);

        await using (var context = CreateDbContext())
        {
            var tracked = await context.RefreshTokens
                .SingleAsync(item => item.Id == first.Id);

            tracked.Consume(replacement, consumedAt);

            await context.SaveChangesAsync();
        }

        var consumedFirst = await ReadTokenAsync(first.Id);

        const string sql = """
            UPDATE refresh_tokens
            SET consumed_at_utc = {0},
                replaced_by_token_id = {1}
            WHERE id = {2}
            """;

        var exception = await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.UniqueViolation,
            consumedAt,
            replacement.Id,
            second.Id);

        Assert.Equal(
            "ux_refresh_tokens_replacement",
            exception.ConstraintName);

        await AssertTokenUnchangedAsync(consumedFirst);
        await AssertTokenUnchangedAsync(second);
        await AssertTokenUnchangedAsync(replacement);
    }

    // ==================================================
    // Restricted deletion
    // ==================================================

    [Fact]
    public async Task Database_ShouldRestrictDeletionOfSessionWithTokens()
    {
        var session = await CreateSessionAsync();
        var token = await CreateTokenAsync(session);

        const string sql = """
            DELETE FROM auth_sessions
            WHERE id = {0}
            """;

        await AssertSqlViolationAsync(
            sql,
            PostgresErrorCodes.RestrictViolation,
            session.Id);

        await using var verificationContext =
            CreateDbContext();

        Assert.True(
            await verificationContext.AuthenticationSessions
                .AnyAsync(item => item.Id == session.Id));

        await AssertTokenUnchangedAsync(token);
    }
}
