
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class PasswordHashingTests
    : IdentityIntegrationTestBase
{
    private const string TestPassword =
        "Mi perro viaja por Marte";

    public PasswordHashingTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task CreateUser_ShouldPersistHashInsteadOfPlainText()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = CreateUser();

        var result = await userManager.CreateAsync(
            user,
            TestPassword);

        Assert.True(result.Succeeded);

        await using var context = CreateDbContext();

        var persistedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == user.Id);

        Assert.False(
            string.IsNullOrWhiteSpace(
                persistedUser.PasswordHash));

        Assert.NotEqual(
            TestPassword,
            persistedUser.PasswordHash);

        Assert.DoesNotContain(
            TestPassword,
            persistedUser.PasswordHash!);

        var passwordHasher = scope.ServiceProvider
            .GetRequiredService<
                IPasswordHasher<ApplicationUser>>();

        var verificationResult =
            passwordHasher.VerifyHashedPassword(
                persistedUser,
                persistedUser.PasswordHash!,
                TestPassword);

        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            verificationResult);
    }

    [Fact]
    public async Task CreateUsers_WithSamePassword_ShouldProduceDifferentHashes()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var firstUser = CreateUser();
        var secondUser = CreateUser();

        var firstResult = await userManager.CreateAsync(
            firstUser,
            TestPassword);

        var secondResult = await userManager.CreateAsync(
            secondUser,
            TestPassword);

        Assert.True(firstResult.Succeeded);
        Assert.True(secondResult.Succeeded);

        await using var context = CreateDbContext();

        var firstPersistedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == firstUser.Id);

        var secondPersistedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == secondUser.Id);

        Assert.False(
            string.IsNullOrWhiteSpace(
                firstPersistedUser.PasswordHash));

        Assert.False(
            string.IsNullOrWhiteSpace(
                secondPersistedUser.PasswordHash));

        Assert.NotEqual(
            firstPersistedUser.PasswordHash,
            secondPersistedUser.PasswordHash);

        var passwordHasher = scope.ServiceProvider
            .GetRequiredService<
                IPasswordHasher<ApplicationUser>>();

        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            passwordHasher.VerifyHashedPassword(
                firstPersistedUser,
                firstPersistedUser.PasswordHash!,
                TestPassword));

        Assert.NotEqual(
            PasswordVerificationResult.Failed,
            passwordHasher.VerifyHashedPassword(
                secondPersistedUser,
                secondPersistedUser.PasswordHash!,
                TestPassword));
    }

    [Fact]
    public async Task CheckPassword_ShouldAcceptCorrectPassword()
    {
        await using var provider = CreateServiceProvider();

        var user = CreateUser();

        await using (var scope = provider.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var result = await userManager.CreateAsync(
                user,
                TestPassword);

            Assert.True(result.Succeeded);
        }

        await using var verificationScope =
            provider.CreateAsyncScope();

        var verificationManager = verificationScope
            .ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var persistedUser =
            await verificationManager.FindByIdAsync(
                user.Id.ToString());

        Assert.NotNull(persistedUser);

        var isValid =
            await verificationManager.CheckPasswordAsync(
                persistedUser!,
                TestPassword);

        Assert.True(isValid);
    }

    [Fact]
    public async Task CheckPassword_ShouldRejectIncorrectPassword()
    {
        await using var provider = CreateServiceProvider();

        var user = CreateUser();

        await using (var scope = provider.CreateAsyncScope())
        {
            var userManager = scope.ServiceProvider
                .GetRequiredService<UserManager<ApplicationUser>>();

            var result = await userManager.CreateAsync(
                user,
                TestPassword);

            Assert.True(result.Succeeded);
        }

        await using var verificationScope =
            provider.CreateAsyncScope();

        var verificationManager = verificationScope
            .ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var persistedUser =
            await verificationManager.FindByIdAsync(
                user.Id.ToString());

        Assert.NotNull(persistedUser);

        var isValid =
            await verificationManager.CheckPasswordAsync(
                persistedUser!,
                "Esta es una contraseña incorrecta");

        Assert.False(isValid);
    }
}
