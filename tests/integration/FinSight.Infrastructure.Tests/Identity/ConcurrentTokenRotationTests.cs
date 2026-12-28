
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Sessions;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class ConcurrentTokenRotationTests
    : IntegrationTestBase
{
    private static readonly DateTime CreatedAtUtc =
        new(2027, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime RotationAtUtc =
        CreatedAtUtc.AddMinutes(15);

    private readonly RefreshTokenGenerator _generator = new();

    public ConcurrentTokenRotationTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    // ==================================================
    // Test data helpers
    // ==================================================

    private async Task<(Guid SessionId, Guid TokenId)>
        CreateSessionWithTokenAsync()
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

    // ==================================================
    // Concurrent operation coordination
    // ==================================================

    private sealed class AsyncGate
    {
        private int _remaining;

        private readonly TaskCompletionSource<bool> _completion =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public AsyncGate(int participants)
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
                participants);

            _remaining = participants;
        }

        public async Task SignalAndWaitAsync(
            CancellationToken cancellationToken)
        {
            if (Interlocked.Decrement(ref _remaining) == 0)
            {
                _completion.TrySetResult(true);
            }

            await _completion.Task.WaitAsync(cancellationToken);
        }
    }

    private sealed record RotationResult(
        bool Succeeded,
        Guid ReplacementId);

    // ==================================================
    // Concurrent rotation helper
    // ==================================================

    private async Task<RotationResult> TryRotateAsync(
        Guid sessionId,
        Guid tokenId,
        AsyncGate gate,
        CancellationToken cancellationToken)
    {
        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync(
                item => item.Id == sessionId,
                cancellationToken);

        var original = await context.RefreshTokens
            .SingleAsync(
                item => item.Id == tokenId,
                cancellationToken);

        Assert.True(session.IsActive(RotationAtUtc));
        Assert.True(original.IsActive(RotationAtUtc));
        Assert.Equal(session.Id, original.SessionId);

        var replacement = new RefreshToken(
            session,
            _generator.Generate().TokenHash,
            RotationAtUtc);

        // All participants must read their original
        // entity versions before attempting to write.

        await gate.SignalAndWaitAsync(cancellationToken);

        await using var transaction =
            await context.Database.BeginTransactionAsync(
                cancellationToken);

        try
        {
            // Update the session first to establish
            // a consistent order for concurrent writes.

            session.RegisterActivity(RotationAtUtc);

            await context.SaveChangesAsync(
                cancellationToken);

            context.RefreshTokens.Add(replacement);

            await context.SaveChangesAsync(
                cancellationToken);

            original.Consume(
                replacement,
                RotationAtUtc);

            await context.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return new RotationResult(
                true,
                replacement.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            await transaction.RollbackAsync(
                CancellationToken.None);

            return new RotationResult(
                false,
                replacement.Id);
        }
    }

    // ==================================================
    // Persisted state verification
    // ==================================================

    private async Task AssertSuccessfulRotationAsync(
        Guid sessionId,
        Guid originalTokenId,
        Guid replacementId)
    {
        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == sessionId);

        var tokens = await context.RefreshTokens
            .AsNoTracking()
            .Where(item => item.SessionId == sessionId)
            .ToListAsync();

        Assert.Equal(2, tokens.Count);

        var original = Assert.Single(
            tokens,
            item => item.Id == originalTokenId);

        var replacement = Assert.Single(
            tokens,
            item => item.Id == replacementId);

        Assert.Equal(
            RotationAtUtc,
            session.LastActivityAtUtc);

        Assert.Equal(
            RotationAtUtc,
            original.ConsumedAtUtc);

        Assert.Equal(
            replacement.Id,
            original.ReplacedByTokenId);

        Assert.Equal(
            RotationAtUtc,
            replacement.CreatedAtUtc);

        Assert.NotEqual(
            original.TokenHash,
            replacement.TokenHash);

        Assert.False(original.IsActive(RotationAtUtc));
        Assert.True(replacement.IsActive(RotationAtUtc));
        Assert.True(session.IsActive(RotationAtUtc));

        Assert.Single(
            tokens,
            item => item.IsActive(RotationAtUtc));
    }

    // ==================================================
    // Multiple rotations of the same token
    // ==================================================

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task ConcurrentRotations_ShouldAllowOnlyOneWinner(
        int participants)
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        var gate = new AsyncGate(participants);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(30));

        var tasks = Enumerable.Range(0, participants)
            .Select(_ => TryRotateAsync(
                sessionId,
                tokenId,
                gate,
                timeout.Token))
            .ToArray();

        var results = await Task.WhenAll(tasks);

        var winner = Assert.Single(
            results,
            result => result.Succeeded);

        var rejected = results
            .Where(result => !result.Succeeded)
            .ToArray();

        Assert.Equal(
            participants - 1,
            rejected.Length);

        await AssertSuccessfulRotationAsync(
            sessionId,
            tokenId,
            winner.ReplacementId);

        var rejectedIds = rejected
            .Select(result => result.ReplacementId)
            .ToArray();

        await using var verificationContext =
            CreateDbContext();

        Assert.False(
            await verificationContext.RefreshTokens
                .AnyAsync(item => rejectedIds.Contains(item.Id)));
    }

    // ==================================================
    // Independent session rotations
    // ==================================================

    [Fact]
    public async Task IndependentSessions_ShouldRotateConcurrently()
    {
        var first = await CreateSessionWithTokenAsync();
        var second = await CreateSessionWithTokenAsync();

        var gate = new AsyncGate(2);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(30));

        var firstTask = TryRotateAsync(
            first.SessionId,
            first.TokenId,
            gate,
            timeout.Token);

        var secondTask = TryRotateAsync(
            second.SessionId,
            second.TokenId,
            gate,
            timeout.Token);

        var results = await Task.WhenAll(
            firstTask,
            secondTask);

        Assert.All(
            results,
            result => Assert.True(result.Succeeded));

        await AssertSuccessfulRotationAsync(
            first.SessionId,
            first.TokenId,
            results[0].ReplacementId);

        await AssertSuccessfulRotationAsync(
            second.SessionId,
            second.TokenId,
            results[1].ReplacementId);
    }

    // ==================================================
    // Concurrent session revocation
    // ==================================================

    private async Task RevokeSessionAsync(
        Guid sessionId,
        AsyncGate gate,
        CancellationToken cancellationToken)
    {
        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .SingleAsync(
                item => item.Id == sessionId,
                cancellationToken);

        var revokedAtUtc = RotationAtUtc.AddMinutes(1);

        session.Revoke(
            SessionRevocationReason.UserLogout,
            revokedAtUtc);

        await gate.SignalAndWaitAsync(cancellationToken);

        try
        {
            await context.SaveChangesAsync(
                cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Rotation won the first write.
            // Reload the current state before revoking.

            await context.Entry(session)
                .ReloadAsync(cancellationToken);

            session.Revoke(
                SessionRevocationReason.UserLogout,
                revokedAtUtc);

            await context.SaveChangesAsync(
                cancellationToken);
        }
    }

    [Fact]
    public async Task ConcurrentRotationAndRevocation_ShouldLeaveNoUsableToken()
    {
        var (sessionId, tokenId) =
            await CreateSessionWithTokenAsync();

        var gate = new AsyncGate(2);

        using var timeout =
            new CancellationTokenSource(
                TimeSpan.FromSeconds(30));

        var rotationTask = TryRotateAsync(
            sessionId,
            tokenId,
            gate,
            timeout.Token);

        var revocationTask = RevokeSessionAsync(
            sessionId,
            gate,
            timeout.Token);

        await Task.WhenAll(
            rotationTask,
            revocationTask);

        var rotation = await rotationTask;

        await using var context = CreateDbContext();

        var session = await context.AuthenticationSessions
            .AsNoTracking()
            .SingleAsync(item => item.Id == sessionId);

        var tokens = await context.RefreshTokens
            .AsNoTracking()
            .Where(item => item.SessionId == sessionId)
            .ToListAsync();

        var verificationTime =
            RotationAtUtc.AddMinutes(2);

        Assert.True(session.IsRevoked());

        Assert.Equal(
            SessionRevocationReason.UserLogout,
            session.RevocationReason);

        Assert.Equal(
            RotationAtUtc.AddMinutes(1),
            session.RevokedAtUtc);

        Assert.False(
            session.IsActive(verificationTime));

        var original = Assert.Single(
            tokens,
            item => item.Id == tokenId);

        if (rotation.Succeeded)
        {
            Assert.Equal(2, tokens.Count);

            var replacement = Assert.Single(
                tokens,
                item => item.Id == rotation.ReplacementId);

            Assert.Equal(
                replacement.Id,
                original.ReplacedByTokenId);

            Assert.Equal(
                RotationAtUtc,
                original.ConsumedAtUtc);
        }
        else
        {
            Assert.Single(tokens);

            Assert.Null(original.ConsumedAtUtc);
            Assert.Null(original.ReplacedByTokenId);

            Assert.DoesNotContain(
                tokens,
                item => item.Id == rotation.ReplacementId);
        }

        var usableTokens = tokens
            .Where(token =>
                session.IsActive(verificationTime) &&
                token.IsActive(verificationTime))
            .ToArray();

        Assert.Empty(usableTokens);
    }
}
