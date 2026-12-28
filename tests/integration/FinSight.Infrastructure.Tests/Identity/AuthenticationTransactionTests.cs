
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Persistence;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AuthenticationTransactionTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime RotationAtUtc =
        CreatedAtUtc.AddMinutes(15);

    private readonly RefreshTokenGenerator _generator = new();

    public AuthenticationTransactionTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    // ==================================================
    // Test data helpers
    // ==================================================

    private static ApplicationUser CreateUser()
    {
        var userId = Guid.NewGuid();
        var email = $"user-{userId:N}@example.test";

        return new ApplicationUser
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
    }

    private async Task<(Guid SessionId, Guid TokenId)>
        CreateSessionWithTokenAsync()
    {
        var user = CreateUser();

        var session = new AuthenticationSession(
            user.Id,
            CreatedAtUtc);

        var token = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            CreatedAtUtc);

        await using var context = CreateDbContext();

        context.Users.Add(user);
        context.AuthenticationSessions.Add(session);
        context.RefreshTokens.Add(token);

        await context.SaveChangesAsync();

        return (session.Id, token.Id);
    }

    private async Task<Guid> RotateTokenAsync(
        FinSightDbContext context,
        Guid sessionId,
        Guid tokenId)
    {
        var session = await context.AuthenticationSessions
            .SingleAsync(item => item.Id == sessionId);

        var original = await context.RefreshTokens
            .SingleAsync(item => item.Id == tokenId);

        var replacement = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            RotationAtUtc);

        // Persist the replacement first to satisfy
        // the immediate self-referencing foreign key.

        context.RefreshTokens.Add(replacement);

        await context.SaveChangesAsync();

        original.Consume(
            replacement,
            RotationAtUtc);

        session.RegisterActivity(RotationAtUtc);

        await context.SaveChangesAsync();

        return replacement.Id;
    }

    private async Task AssertOriginalStateAsync(
        Guid sessionId,
        Guid tokenId,
        Guid replacementId)
    {
        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == sessionId);

        var original = await context.RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == tokenId);

        Assert.Equal(
            CreatedAtUtc,
            session.LastActivityAtUtc);

        Assert.Null(session.RevokedAtUtc);
        Assert.Null(original.ConsumedAtUtc);
        Assert.Null(original.RevokedAtUtc);
        Assert.Null(original.ReplacedByTokenId);

        Assert.True(session.IsActive(RotationAtUtc));
        Assert.True(original.IsActive(RotationAtUtc));

        Assert.False(
            await context.RefreshTokens
                .AnyAsync(item => item.Id == replacementId));

        Assert.Equal(
            1,
            await context.RefreshTokens
                .CountAsync(item => item.SessionId == sessionId));
    }

    // ==================================================
    // Successful transaction
    // ==================================================

    [Fact]
    public async Task Rotation_ShouldPersistAllChangesAfterCommit()
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        Guid replacementId;

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            replacementId = await RotateTokenAsync(
                context,
                sessionId,
                tokenId);

            await transaction.CommitAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var session = await verificationContext
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == sessionId);

        var original = await verificationContext
            .RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == tokenId);

        var replacement = await verificationContext
            .RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == replacementId);

        Assert.Equal(
            RotationAtUtc,
            session.LastActivityAtUtc);

        Assert.Equal(
            RotationAtUtc,
            original.ConsumedAtUtc);

        Assert.Equal(
            replacementId,
            original.ReplacedByTokenId);

        Assert.Equal(
            sessionId,
            replacement.SessionId);

        Assert.False(original.IsActive(RotationAtUtc));
        Assert.True(replacement.IsActive(RotationAtUtc));
        Assert.True(session.IsActive(RotationAtUtc));

        Assert.Equal(
            2,
            await verificationContext.RefreshTokens
                .CountAsync(item => item.SessionId == sessionId));
    }

    // ==================================================
    // Explicit rollback
    // ==================================================

    [Fact]
    public async Task Rotation_ShouldRevertAllChangesAfterRollback()
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        Guid replacementId;

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            replacementId = await RotateTokenAsync(
                context,
                sessionId,
                tokenId);

            Assert.True(
                await context.RefreshTokens
                    .AnyAsync(item => item.Id == replacementId));

            await transaction.RollbackAsync();
        }

        await AssertOriginalStateAsync(
            sessionId,
            tokenId,
            replacementId);
    }

    // ==================================================
    // Transaction disposal without commit
    // ==================================================

    [Fact]
    public async Task Rotation_ShouldRollbackWhenTransactionIsDisposed()
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        Guid replacementId;

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            replacementId = await RotateTokenAsync(
                context,
                sessionId,
                tokenId);

            // Intentionally leave the transaction
            // without calling CommitAsync.
        }

        await AssertOriginalStateAsync(
            sessionId,
            tokenId,
            replacementId);
    }

    // ==================================================
    // Database constraint failure
    // ==================================================

    [Fact]
    public async Task Rotation_ShouldRollbackAfterConstraintFailure()
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        Guid replacementId;

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            replacementId = await RotateTokenAsync(
                context,
                sessionId,
                tokenId);

            var original = await context.RefreshTokens
                .SingleAsync(item => item.Id == tokenId);

            // Force a duplicate token hash after
            // the rotation changes have been saved.

            var exception =
                await Assert.ThrowsAsync<PostgresException>(
                    async () =>
                    {
                        await context.Database
                            .ExecuteSqlInterpolatedAsync(
                                $"""
                                UPDATE refresh_tokens
                                SET token_hash = {original.TokenHash}
                                WHERE id = {replacementId}
                                """);
                    });

            Assert.Equal(
                PostgresErrorCodes.UniqueViolation,
                exception.SqlState);

            Assert.Equal(
                "ux_refresh_tokens_hash",
                exception.ConstraintName);

            await transaction.RollbackAsync();
        }

        await AssertOriginalStateAsync(
            sessionId,
            tokenId,
            replacementId);
    }

    // ==================================================
    // Optimistic concurrency failure
    // ==================================================

    [Fact]
    public async Task Rotation_ShouldRollbackAfterConcurrencyFailure()
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        var revokedAtUtc =
            CreatedAtUtc.AddMinutes(5);

        Guid replacementId;

        await using (var rotationContext = CreateDbContext())
        {
            var session = await rotationContext
                .AuthenticationSessions
                .SingleAsync(item => item.Id == sessionId);

            var original = await rotationContext
                .RefreshTokens
                .SingleAsync(item => item.Id == tokenId);

            // Another context modifies the original
            // token after the rotation context reads it.

            await using (var revocationContext = CreateDbContext())
            {
                var current = await revocationContext
                    .RefreshTokens
                    .SingleAsync(item => item.Id == tokenId);

                current.Revoke(revokedAtUtc);

                await revocationContext.SaveChangesAsync();
            }

            await using var transaction =
                await rotationContext.Database
                    .BeginTransactionAsync();

            var replacement = new RefreshToken(
                session,
                _generator.Generate().TokenHash,
                RotationAtUtc);

            replacementId = replacement.Id;

            rotationContext.RefreshTokens.Add(replacement);

            await rotationContext.SaveChangesAsync();

            // The tracked original token still contains
            // the stale version read before revocation.

            original.Consume(
                replacement,
                RotationAtUtc);

            session.RegisterActivity(RotationAtUtc);

            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(
                async () =>
                {
                    await rotationContext.SaveChangesAsync();
                });

            await transaction.RollbackAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persistedSession = await verificationContext
            .AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == sessionId);

        var persistedOriginal = await verificationContext
            .RefreshTokens
            .AsNoTracking()
            .SingleAsync(item => item.Id == tokenId);

        // Preserve the successful revocation performed
        // by the independent context.

        Assert.Equal(
            revokedAtUtc,
            persistedOriginal.RevokedAtUtc);

        Assert.Null(persistedOriginal.ConsumedAtUtc);
        Assert.Null(persistedOriginal.ReplacedByTokenId);

        Assert.False(
            persistedOriginal.IsActive(RotationAtUtc));

        Assert.Equal(
            CreatedAtUtc,
            persistedSession.LastActivityAtUtc);

        Assert.False(
            await verificationContext.RefreshTokens
                .AnyAsync(item => item.Id == replacementId));

        Assert.Equal(
            1,
            await verificationContext.RefreshTokens
                .CountAsync(item => item.SessionId == sessionId));
    }

    // ==================================================
    // Session creation atomicity
    // ==================================================

    [Fact]
    public async Task SessionCreation_ShouldRollbackSessionAndToken()
    {
        var user = CreateUser();

        // The user exists before the authentication
        // transaction begins.

        await using (var setupContext = CreateDbContext())
        {
            setupContext.Users.Add(user);

            await setupContext.SaveChangesAsync();
        }

        var session = new AuthenticationSession(
            user.Id,
            CreatedAtUtc);

        var token = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            CreatedAtUtc);

        await using (var context = CreateDbContext())
        {
            await using var transaction =
                await context.Database.BeginTransactionAsync();

            context.AuthenticationSessions.Add(session);

            await context.SaveChangesAsync();

            context.RefreshTokens.Add(token);

            await context.SaveChangesAsync();

            await transaction.RollbackAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        Assert.True(
            await verificationContext.Users
                .AnyAsync(item => item.Id == user.Id));

        Assert.False(
            await verificationContext.AuthenticationSessions
                .AnyAsync(item => item.Id == session.Id));

        Assert.False(
            await verificationContext.RefreshTokens
                .AnyAsync(item => item.Id == token.Id));
    }
}
