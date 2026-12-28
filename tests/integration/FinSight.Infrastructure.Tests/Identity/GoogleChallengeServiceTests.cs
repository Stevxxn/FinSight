
using FinSight.Infrastructure.Identity.Google;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class GoogleChallengeServiceTests
    : IdentityIntegrationTestBase
{
    private readonly RefreshTokenGenerator _generator = new();

    private readonly TestClock _clock = new();

    public GoogleChallengeServiceTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task CreateAsync_GeneratesValidChallenge()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        Assert.True(
            _generator.IsValidFormat(challenge.Nonce));

        Assert.True(
            _generator.IsValidFormat(
                challenge.BrowserBinding));

        Assert.NotEqual(
            challenge.Nonce,
            challenge.BrowserBinding);

        Assert.Equal(
            _clock.GetUtcNow().UtcDateTime.AddMinutes(5),
            challenge.ExpiresAtUtc);
    }

    [Fact]
    public async Task CreateAsync_StoresOnlyHashes()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        var stored = await context
            .GoogleAuthenticationChallenges
            .AsNoTracking()
            .SingleAsync();

        Assert.NotEqual(Guid.Empty, stored.Id);

        Assert.Equal(
            _generator.Hash(challenge.Nonce),
            stored.NonceHash);

        Assert.Equal(
            _generator.Hash(challenge.BrowserBinding),
            stored.BrowserBindingHash);

        Assert.NotEqual(
            challenge.Nonce,
            stored.NonceHash);

        Assert.NotEqual(
            challenge.BrowserBinding,
            stored.BrowserBindingHash);

        Assert.Equal(
            _clock.GetUtcNow().UtcDateTime,
            stored.CreatedAtUtc);

        Assert.Equal(
            challenge.ExpiresAtUtc,
            stored.ExpiresAtUtc);
    }

    [Fact]
    public async Task CreateAsync_MultipleChallenges_AreUnique()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var first = await service.CreateAsync();

        var second = await service.CreateAsync();

        Assert.NotEqual(first.Nonce, second.Nonce);

        Assert.NotEqual(
            first.BrowserBinding,
            second.BrowserBinding);

        Assert.Equal(
            2,
            await context
                .GoogleAuthenticationChallenges
                .CountAsync());
    }

    [Fact]
    public async Task ConsumeAsync_ValidChallenge_Succeeds()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        var consumed = await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding);

        Assert.True(consumed);

        Assert.False(
            await context
                .GoogleAuthenticationChallenges
                .AnyAsync());
    }

    [Fact]
    public async Task ConsumeAsync_ReusedChallenge_IsRejected()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        Assert.True(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));

        Assert.False(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));
    }

    [Fact]
    public async Task ConsumeAsync_WrongBinding_IsRejected()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        var wrongBinding = _generator.Generate().RawToken;

        Assert.False(await service.ConsumeAsync(
            challenge.Nonce,
            wrongBinding));

        Assert.True(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));
    }

    [Fact]
    public async Task ConsumeAsync_WrongNonce_IsRejected()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        var wrongNonce = _generator.Generate().RawToken;

        Assert.False(await service.ConsumeAsync(
            wrongNonce,
            challenge.BrowserBinding));

        Assert.True(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    public async Task ConsumeAsync_InvalidNonce_IsRejected(
        string? nonce)
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        Assert.False(await service.ConsumeAsync(
            nonce,
            challenge.BrowserBinding));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid")]
    public async Task ConsumeAsync_InvalidBinding_IsRejected(
        string? binding)
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        Assert.False(await service.ConsumeAsync(
            challenge.Nonce,
            binding));
    }

    [Fact]
    public async Task ConsumeAsync_BeforeExpiration_Succeeds()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        _clock.Advance(TimeSpan.FromSeconds(299));

        Assert.True(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));
    }

    [Theory]
    [InlineData(300)]
    [InlineData(301)]
    [InlineData(600)]
    public async Task ConsumeAsync_ExpiredChallenge_IsRejected(
        int elapsedSeconds)
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        _clock.Advance(
            TimeSpan.FromSeconds(elapsedSeconds));

        Assert.False(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));
    }

    [Fact]
    public async Task ConsumeAsync_FutureChallenge_IsRejected()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        _clock.Advance(TimeSpan.FromSeconds(-1));

        Assert.False(await service.ConsumeAsync(
            challenge.Nonce,
            challenge.BrowserBinding));
    }

    [Fact]
    public async Task DeleteExpiredAsync_RemovesOnlyExpired()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        await service.CreateAsync();

        _clock.Advance(TimeSpan.FromMinutes(4));

        var active = await service.CreateAsync();

        _clock.Advance(TimeSpan.FromMinutes(1));

        var deleted = await service.DeleteExpiredAsync();

        Assert.Equal(1, deleted);

        var remaining = await context
            .GoogleAuthenticationChallenges
            .AsNoTracking()
            .SingleAsync();

        Assert.Equal(
            _generator.Hash(active.Nonce),
            remaining.NonceHash);
    }

    [Fact]
    public async Task DeleteExpiredAsync_NoExpiredChallenges()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        await service.CreateAsync();

        Assert.Equal(
            0,
            await service.DeleteExpiredAsync());

        Assert.Equal(
            1,
            await context
                .GoogleAuthenticationChallenges
                .CountAsync());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task ConsumeAsync_ConcurrentRequests_OnlyOneSucceeds(
        int requestCount)
    {
        await using var setupContext = CreateDbContext();

        var setupService = new GoogleChallengeService(
            setupContext, _generator, _clock);

        var challenge = await setupService.CreateAsync();

        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> Consume()
        {
            await using var context = CreateDbContext();

            var service = new GoogleChallengeService(
                context, _generator, _clock);

            await gate.Task;

            return await service.ConsumeAsync(
                challenge.Nonce,
                challenge.BrowserBinding);
        }

        var tasks = Enumerable.Range(0, requestCount)
            .Select(_ => Consume())
            .ToArray();

        gate.SetResult(true);

        var results = await Task.WhenAll(tasks);

        Assert.Equal(
            1,
            results.Count(result => result));

        Assert.Equal(
            requestCount - 1,
            results.Count(result => !result));

        Assert.False(
            await setupContext
                .GoogleAuthenticationChallenges
                .AnyAsync());
    }

    [Fact]
    public async Task ChallengeMaterial_ToString_RedactsSecrets()
    {
        await using var context = CreateDbContext();

        var service = new GoogleChallengeService(
            context, _generator, _clock);

        var challenge = await service.CreateAsync();

        var representation = challenge.ToString();

        Assert.DoesNotContain(
            challenge.Nonce,
            representation);

        Assert.DoesNotContain(
            challenge.BrowserBinding,
            representation);
    }

    private sealed class TestClock : TimeProvider
    {
        private DateTimeOffset _now = new(
            2026, 12, 28, 12, 0, 0,
            TimeSpan.Zero);

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        public void Advance(TimeSpan duration)
        {
            _now = _now.Add(duration);
        }
    }
}
