using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FinSight.Infrastructure.Identity.Google;

public sealed class GoogleChallengeService(
    FinSightDbContext context,
    RefreshTokenGenerator tokenGenerator,
    TimeProvider timeProvider)
{
    public async Task<GoogleChallengeMaterial> CreateAsync(
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        now = now.AddTicks(-(now.Ticks % 10));

        var nonce = tokenGenerator.Generate();

        var binding = tokenGenerator.Generate();

        var challenge = new GoogleAuthenticationChallenge(
            nonce.TokenHash,
            binding.TokenHash,
            now);

        context.GoogleAuthenticationChallenges.Add(challenge);

        await context.SaveChangesAsync(cancellationToken);

        return new GoogleChallengeMaterial(
            nonce.RawToken,
            binding.RawToken,
            challenge.ExpiresAtUtc);
    }

    public async Task<bool> ConsumeAsync(
        string? nonce,
        string? browserBinding,
        CancellationToken cancellationToken = default)
    {
        if (!tokenGenerator.IsValidFormat(nonce)
            || !tokenGenerator.IsValidFormat(browserBinding))
        {
            return false;
        }

        var nonceHash = tokenGenerator.Hash(nonce!);

        var bindingHash = tokenGenerator.Hash(browserBinding!);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        var affectedRows = await context
            .GoogleAuthenticationChallenges
            .Where(challenge =>
                challenge.NonceHash == nonceHash
                && challenge.BrowserBindingHash == bindingHash
                && challenge.CreatedAtUtc <= now
                && challenge.ExpiresAtUtc > now)
            .ExecuteDeleteAsync(cancellationToken);

        return affectedRows == 1;
    }

    public Task<int> DeleteExpiredAsync(
        CancellationToken cancellationToken = default)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;

        return context.GoogleAuthenticationChallenges
            .Where(challenge =>
                challenge.ExpiresAtUtc <= now)
            .ExecuteDeleteAsync(cancellationToken);
    }
}
