
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class AccountLockoutTests
    : IdentityIntegrationTestBase
{
    private const string TestPassword =
        "Mi perro viaja por Marte";

    private const string IncorrectPassword =
        "Esta contraseña es incorrecta";

    public AccountLockoutTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task FailedAttempts_ShouldLockAccountAfterFiveFailures()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var signInManager = scope.ServiceProvider
            .GetRequiredService<SignInManager<ApplicationUser>>();

        var user = CreateUser();

        var creationResult = await userManager.CreateAsync(
            user,
            TestPassword);

        Assert.True(creationResult.Succeeded);

        for (var attempt = 1; attempt <= 4; attempt++)
        {
            var result =
                await signInManager.CheckPasswordSignInAsync(
                    user,
                    IncorrectPassword,
                    lockoutOnFailure: true);

            Assert.False(result.Succeeded);
            Assert.False(result.IsLockedOut);

            Assert.Equal(
                attempt,
                await userManager.GetAccessFailedCountAsync(user));
        }

        var beforeLockout = DateTimeOffset.UtcNow;

        var fifthResult =
            await signInManager.CheckPasswordSignInAsync(
                user,
                IncorrectPassword,
                lockoutOnFailure: true);

        var afterLockout = DateTimeOffset.UtcNow;

        Assert.True(fifthResult.IsLockedOut);

        Assert.True(
            await userManager.IsLockedOutAsync(user));

        await using var context = CreateDbContext();

        var persistedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == user.Id);

        Assert.NotNull(persistedUser.LockoutEnd);

        Assert.InRange(
            persistedUser.LockoutEnd!.Value,
            beforeLockout.AddMinutes(15).AddSeconds(-1),
            afterLockout.AddMinutes(15).AddSeconds(1));
    }

    [Fact]
    public async Task LockedAccount_ShouldRejectCorrectPassword()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var signInManager = scope.ServiceProvider
            .GetRequiredService<SignInManager<ApplicationUser>>();

        var user = CreateUser();

        var creationResult = await userManager.CreateAsync(
            user,
            TestPassword);

        Assert.True(creationResult.Succeeded);

        var lockoutResult =
            await userManager.SetLockoutEndDateAsync(
                user,
                DateTimeOffset.UtcNow.AddMinutes(15));

        Assert.True(lockoutResult.Succeeded);

        var signInResult =
            await signInManager.CheckPasswordSignInAsync(
                user,
                TestPassword,
                lockoutOnFailure: true);

        Assert.False(signInResult.Succeeded);
        Assert.True(signInResult.IsLockedOut);
    }

    [Fact]
    public async Task SuccessfulSignIn_ShouldResetFailedAttempts()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var signInManager = scope.ServiceProvider
            .GetRequiredService<SignInManager<ApplicationUser>>();

        var user = CreateUser();

        var creationResult = await userManager.CreateAsync(
            user,
            TestPassword);

        Assert.True(creationResult.Succeeded);

        for (var attempt = 1; attempt <= 3; attempt++)
        {
            var failedResult =
                await signInManager.CheckPasswordSignInAsync(
                    user,
                    IncorrectPassword,
                    lockoutOnFailure: true);

            Assert.False(failedResult.Succeeded);
            Assert.False(failedResult.IsLockedOut);
        }

        Assert.Equal(
            3,
            await userManager.GetAccessFailedCountAsync(user));

        var successfulResult =
            await signInManager.CheckPasswordSignInAsync(
                user,
                TestPassword,
                lockoutOnFailure: true);

        Assert.True(successfulResult.Succeeded);

        Assert.Equal(
            0,
            await userManager.GetAccessFailedCountAsync(user));

        await using var context = CreateDbContext();

        var persistedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == user.Id);

        Assert.Equal(0, persistedUser.AccessFailedCount);
    }
}
