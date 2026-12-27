
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class PasswordValidationTests
    : IdentityIntegrationTestBase
{
    public PasswordValidationTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Theory]
    [InlineData("Hola123", "PasswordTooShort")]
    [InlineData("passwordpassword", "PasswordBlocked")]
    [InlineData("PASSWORDPASSWORD", "PasswordBlocked")]
    [InlineData("123456789012345", "PasswordBlocked")]
    [InlineData("zzzzzzzzzzzzzzz", "PasswordRepeatedCharacters")]
    [InlineData("", "PasswordRequired")]
    public async Task CreateUser_ShouldRejectInvalidPassword(
        string password,
        string expectedErrorCode)
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = CreateUser();

        var result = await userManager.CreateAsync(
            user,
            password);

        Assert.False(result.Succeeded);

        Assert.Contains(
            result.Errors,
            error => error.Code == expectedErrorCode);

        var persistedUser =
            await userManager.FindByIdAsync(
                user.Id.ToString());

        Assert.Null(persistedUser);
    }

    [Theory]
    [InlineData("Mi perro viaja por Marte")]
    [InlineData("cafe con leche y tostadas")]
    [InlineData("Mañana visitaré las montañas")]
    public async Task CreateUser_ShouldAcceptValidPassphrase(
        string password)
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = CreateUser();

        var result = await userManager.CreateAsync(
            user,
            password);

        Assert.True(
            result.Succeeded,
            string.Join(
                "; ",
                result.Errors.Select(error => error.Description)));

        Assert.NotNull(
            await userManager.FindByIdAsync(
                user.Id.ToString()));
    }

    [Fact]
    public async Task CreateUser_ShouldRejectPasswordMatchingEmail()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = CreateUser();

        var result = await userManager.CreateAsync(
            user,
            user.Email!);

        Assert.False(result.Succeeded);

        Assert.Contains(
            result.Errors,
            error =>
                error.Code == "PasswordMatchesUserIdentity");
    }

    [Fact]
    public async Task CreateUser_ShouldAcceptMaximumLength()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var password = string.Concat(
            Enumerable.Repeat("Ab3x", 32));

        Assert.Equal(128, password.Length);

        var result = await userManager.CreateAsync(
            CreateUser(),
            password);

        Assert.True(result.Succeeded);
    }

    [Fact]
    public async Task CreateUser_ShouldRejectExcessiveLength()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var password = string.Concat(
            Enumerable.Repeat("Ab3x", 32)) + "Z";

        Assert.Equal(129, password.Length);

        var result = await userManager.CreateAsync(
            CreateUser(),
            password);

        Assert.False(result.Succeeded);

        Assert.Contains(
            result.Errors,
            error => error.Code == "PasswordTooLong");
    }
}
