
using FinSight.Application.Authentication.Contracts;
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Google;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Identity.Tokens;
using FinSight.Infrastructure.Tests.Fixtures;
using FinSight.Infrastructure.Tests.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class GoogleAuthenticationServiceTests
    : IdentityIntegrationTestBase
{
    private const string Email =
        "google-user@example.test";

    private const string Subject =
        "google-test-subject-123456";

    private readonly FakeGoogleTokenValidator _validator = new();

    public GoogleAuthenticationServiceTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    private async Task<ServiceProvider> CreateProviderAsync()
    {
        var provider = IdentityServiceFactory.Create(
            Fixture,
            _validator);

        await using var scope = provider.CreateAsyncScope();

        var initializer = scope.ServiceProvider
            .GetRequiredService<IdentityInitializer>();

        await initializer.InitializeAsync();

        return provider;
    }

    private async Task<AuthenticationResult> LoginAsync(
        IServiceProvider provider,
        string email = Email,
        string subject = Subject,
        bool emailVerified = true)
    {
        await using var scope = provider.CreateAsyncScope();

        var challenges = scope.ServiceProvider
            .GetRequiredService<GoogleChallengeService>();

        var authentication = scope.ServiceProvider
            .GetRequiredService<GoogleAuthenticationService>();

        var challenge = await challenges.CreateAsync();

        var token = _validator.RegisterIdentity(
            new GoogleIdentity(
                subject,
                email,
                emailVerified,
                challenge.Nonce));

        return await authentication.LoginAsync(
            token,
            challenge.BrowserBinding);
    }

    [Fact]
    public async Task LoginAsync_NewGoogleUser_CreatesAccount()
    {
        await using var provider = await CreateProviderAsync();

        var result = await LoginAsync(provider);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.NotNull(result.AccessToken);
        Assert.NotNull(result.RefreshToken);
        Assert.NotNull(result.SessionId);

        Assert.Equal(Email, result.User.Email);

        Assert.Equal(
            "User",
            Assert.Single(result.User.Roles));

        await using var context = CreateDbContext();

        var user = await context.Users.SingleAsync();

        Assert.Equal(result.User.Id, user.Id);
        Assert.Null(user.PasswordHash);
        Assert.False(user.EmailConfirmed);
        Assert.True(user.LockoutEnabled);

        var login = await context.UserLogins.SingleAsync();

        Assert.Equal("Google", login.LoginProvider);
        Assert.Equal(Subject, login.ProviderKey);
        Assert.Equal(user.Id, login.UserId);
    }

    [Fact]
    public async Task LoginAsync_NewUser_CreatesSessionAndToken()
    {
        await using var provider = await CreateProviderAsync();

        var result = await LoginAsync(provider);

        Assert.True(result.Succeeded);

        await using var context = CreateDbContext();

        var session = await context
            .AuthenticationSessions.SingleAsync();

        var refreshToken = await context
            .RefreshTokens.SingleAsync();

        var generator = provider
            .GetRequiredService<RefreshTokenGenerator>();

        Assert.Equal(result.User!.Id, session.UserId);
        Assert.Equal(result.SessionId!.Value, session.Id);
        Assert.Equal(session.Id, refreshToken.SessionId);

        Assert.Equal(
            generator.Hash(result.RefreshToken!),
            refreshToken.TokenHash);

        Assert.NotEqual(
            result.RefreshToken,
            refreshToken.TokenHash);
    }

    [Fact]
    public async Task LoginAsync_ExistingGoogleUser_ReusesAccount()
    {
        await using var provider = await CreateProviderAsync();

        var first = await LoginAsync(provider);

        var second = await LoginAsync(provider);

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);

        Assert.Equal(first.User!.Id, second.User!.Id);

        Assert.NotEqual(
            first.SessionId,
            second.SessionId);

        Assert.NotEqual(
            first.RefreshToken,
            second.RefreshToken);

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        Assert.Equal(1, await context.UserLogins.CountAsync());

        Assert.Equal(
            2,
            await context.AuthenticationSessions.CountAsync());

        Assert.Equal(
            2,
            await context.RefreshTokens.CountAsync());
    }

    [Fact]
    public async Task LoginAsync_ExistingSubject_UsesStoredEmail()
    {
        await using var provider = await CreateProviderAsync();

        var first = await LoginAsync(provider);

        var second = await LoginAsync(
            provider,
            email: "changed-email@example.test");

        Assert.True(first.Succeeded);
        Assert.True(second.Succeeded);

        Assert.Equal(first.User!.Id, second.User!.Id);
        Assert.Equal(Email, second.User.Email);

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        var user = await context.Users.SingleAsync();

        Assert.Equal(Email, user.Email);
    }

    [Theory]
    [InlineData("google-user@example.test")]
    [InlineData("GOOGLE-USER@EXAMPLE.TEST")]
    public async Task LoginAsync_LocalEmailExists_DoesNotLink(
        string googleEmail)
    {
        await using var provider = await CreateProviderAsync();

        await using (var scope = provider.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = Email,
                Email = Email
            };

            var creation = await manager.CreateAsync(
                user,
                "Mi perro viaja por Marte");

            Assert.True(creation.Succeeded);

            Assert.True(
                (await manager.AddToRoleAsync(
                    user, "User")).Succeeded);
        }

        var result = await LoginAsync(
            provider,
            email: googleEmail);

        Assert.False(result.Succeeded);

        Assert.Equal(
            AuthenticationError.DuplicateEmail,
            result.Error);

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        Assert.Empty(await context.UserLogins.ToListAsync());

        Assert.Empty(
            await context.AuthenticationSessions.ToListAsync());

        Assert.Empty(
            await context.RefreshTokens.ToListAsync());
    }

    [Fact]
    public async Task LoginAsync_DifferentSubjectSameEmail_IsRejected()
    {
        await using var provider = await CreateProviderAsync();

        var first = await LoginAsync(provider);

        Assert.True(first.Succeeded);

        var second = await LoginAsync(
            provider,
            subject: "different-google-subject");

        Assert.False(second.Succeeded);

        Assert.Equal(
            AuthenticationError.DuplicateEmail,
            second.Error);

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        Assert.Equal(1, await context.UserLogins.CountAsync());

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task LoginAsync_UnverifiedEmail_IsRejected()
    {
        await using var provider = await CreateProviderAsync();

        var result = await LoginAsync(
            provider,
            emailVerified: false);

        Assert.False(result.Succeeded);

        Assert.Equal(
            AuthenticationError.InvalidCredentials,
            result.Error);

        await using var context = CreateDbContext();

        Assert.Empty(await context.Users.ToListAsync());

        Assert.Empty(
            await context.AuthenticationSessions.ToListAsync());
    }

    [Fact]
    public async Task LoginAsync_InvalidToken_IsRejected()
    {
        await using var provider = await CreateProviderAsync();

        await using var scope = provider.CreateAsyncScope();

        var challenges = scope.ServiceProvider
            .GetRequiredService<GoogleChallengeService>();

        var authentication = scope.ServiceProvider
            .GetRequiredService<GoogleAuthenticationService>();

        var challenge = await challenges.CreateAsync();

        var result = await authentication.LoginAsync(
            "invalid-google-token",
            challenge.BrowserBinding);

        Assert.False(result.Succeeded);

        Assert.Equal(
            AuthenticationError.InvalidCredentials,
            result.Error);

        await using var context = CreateDbContext();

        Assert.Empty(await context.Users.ToListAsync());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("invalid-binding")]
    public async Task LoginAsync_InvalidBinding_IsRejected(
        string? binding)
    {
        await using var provider = await CreateProviderAsync();

        await using var scope = provider.CreateAsyncScope();

        var challenges = scope.ServiceProvider
            .GetRequiredService<GoogleChallengeService>();

        var authentication = scope.ServiceProvider
            .GetRequiredService<GoogleAuthenticationService>();

        var challenge = await challenges.CreateAsync();

        var token = _validator.RegisterIdentity(
            new GoogleIdentity(
                Subject,
                Email,
                true,
                challenge.Nonce));

        var result = await authentication.LoginAsync(
            token,
            binding);

        Assert.False(result.Succeeded);

        await using var context = CreateDbContext();

        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task LoginAsync_ReusedChallenge_IsRejected()
    {
        await using var provider = await CreateProviderAsync();

        await using var scope = provider.CreateAsyncScope();

        var challenges = scope.ServiceProvider
            .GetRequiredService<GoogleChallengeService>();

        var authentication = scope.ServiceProvider
            .GetRequiredService<GoogleAuthenticationService>();

        var challenge = await challenges.CreateAsync();

        var token = _validator.RegisterIdentity(
            new GoogleIdentity(
                Subject,
                Email,
                true,
                challenge.Nonce));

        var first = await authentication.LoginAsync(
            token,
            challenge.BrowserBinding);

        var second = await authentication.LoginAsync(
            token,
            challenge.BrowserBinding);

        Assert.True(first.Succeeded);
        Assert.False(second.Succeeded);

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task LoginAsync_LockedUser_IsRejected()
    {
        await using var provider = await CreateProviderAsync();

        var first = await LoginAsync(provider);

        Assert.True(first.Succeeded);

        await using (var scope = provider.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByIdAsync(
                first.User!.Id.ToString());

            Assert.NotNull(user);

            var locked = await manager.SetLockoutEndDateAsync(
                user,
                DateTimeOffset.UtcNow.AddMinutes(15));

            Assert.True(locked.Succeeded);
        }

        var second = await LoginAsync(provider);

        Assert.False(second.Succeeded);

        Assert.Equal(
            AuthenticationError.AccountLocked,
            second.Error);

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());
    }

    [Fact]
    public async Task LoginAsync_TwoFactorEnabled_DoesNotBypassMfa()
    {
        await using var provider = await CreateProviderAsync();

        var first = await LoginAsync(provider);

        Assert.True(first.Succeeded);

        await using (var scope = provider.CreateAsyncScope())
        {
            var manager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var user = await manager.FindByIdAsync(
                first.User!.Id.ToString());

            Assert.NotNull(user);

            var updated = await manager.SetTwoFactorEnabledAsync(
                user,
                true);

            Assert.True(updated.Succeeded);
        }

        var second = await LoginAsync(provider);

        Assert.False(second.Succeeded);

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    [InlineData(10)]
    public async Task LoginAsync_ConcurrentReplay_OnlyOneSucceeds(
        int requestCount)
    {
        await using var provider = await CreateProviderAsync();

        await using var setupScope = provider.CreateAsyncScope();

        var challenges = setupScope.ServiceProvider
            .GetRequiredService<GoogleChallengeService>();

        var challenge = await challenges.CreateAsync();

        var token = _validator.RegisterIdentity(
            new GoogleIdentity(
                Subject,
                Email,
                true,
                challenge.Nonce));

        var gate = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<AuthenticationResult> Attempt()
        {
            await using var scope = provider.CreateAsyncScope();

            var authentication = scope.ServiceProvider
                .GetRequiredService<GoogleAuthenticationService>();

            await gate.Task;

            return await authentication.LoginAsync(
                token,
                challenge.BrowserBinding);
        }

        var tasks = Enumerable.Range(0, requestCount)
            .Select(_ => Attempt())
            .ToArray();

        gate.SetResult(true);

        var results = await Task.WhenAll(tasks);

        Assert.Single(
            results,
            result => result.Succeeded);

        Assert.Equal(
            requestCount - 1,
            results.Count(result => !result.Succeeded));

        await using var context = CreateDbContext();

        Assert.Equal(1, await context.Users.CountAsync());

        Assert.Equal(1, await context.UserLogins.CountAsync());

        Assert.Equal(
            1,
            await context.AuthenticationSessions.CountAsync());

        Assert.Equal(
            1,
            await context.RefreshTokens.CountAsync());
    }
}
