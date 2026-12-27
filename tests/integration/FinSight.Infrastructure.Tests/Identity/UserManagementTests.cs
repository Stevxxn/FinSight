
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class UserManagementTests
    : IdentityIntegrationTestBase
{
    private const string TestPassword =
        "Mi perro viaja por Marte";

    public UserManagementTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task CreateUser_ShouldPersistIdentityProperties()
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

        Assert.NotEqual(Guid.Empty, persistedUser.Id);

        Assert.Equal(user.Email, persistedUser.Email);
        Assert.Equal(user.UserName, persistedUser.UserName);

        Assert.Equal(
            user.Email!.ToUpperInvariant(),
            persistedUser.NormalizedEmail);

        Assert.Equal(
            user.UserName!.ToUpperInvariant(),
            persistedUser.NormalizedUserName);

        Assert.False(persistedUser.EmailConfirmed);
        Assert.True(persistedUser.LockoutEnabled);

        Assert.Equal(0, persistedUser.AccessFailedCount);
        Assert.Null(persistedUser.LockoutEnd);

        Assert.False(
            string.IsNullOrWhiteSpace(
                persistedUser.SecurityStamp));

        Assert.False(
            string.IsNullOrWhiteSpace(
                persistedUser.ConcurrencyStamp));

        Assert.NotEqual(
            default(DateTime),
            persistedUser.CreatedAtUtc);

        Assert.Equal(
            DateTimeKind.Utc,
            persistedUser.CreatedAtUtc.Kind);
    }

    [Fact]
    public async Task CreateUser_ShouldRejectDuplicateEmail()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var firstUser = CreateUser();

        var firstResult = await userManager.CreateAsync(
            firstUser,
            TestPassword);

        Assert.True(firstResult.Succeeded);

        var secondUser = CreateUser();

        secondUser.Email =
            firstUser.Email!.ToUpperInvariant();

        var secondResult = await userManager.CreateAsync(
            secondUser,
            TestPassword);

        Assert.False(secondResult.Succeeded);

        Assert.Contains(
            secondResult.Errors,
            error => error.Code == "DuplicateEmail");

        await using var context = CreateDbContext();

        Assert.Equal(
            1,
            await context.Users.CountAsync());
    }

    [Fact]
    public async Task FindByEmail_ShouldBeCaseInsensitive()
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

        await using var lookupScope =
            provider.CreateAsyncScope();

        var lookupManager = lookupScope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var persistedUser =
            await lookupManager.FindByEmailAsync(
                user.Email!.ToUpperInvariant());

        Assert.NotNull(persistedUser);
        Assert.Equal(user.Id, persistedUser!.Id);
    }

    [Fact]
    public async Task CreateUser_WithoutPassword_ShouldBeSupported()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var user = CreateUser();

        var result = await userManager.CreateAsync(user);

        Assert.True(result.Succeeded);

        await using var context = CreateDbContext();

        var persistedUser = await context.Users
            .AsNoTracking()
            .SingleAsync(item => item.Id == user.Id);

        Assert.Null(persistedUser.PasswordHash);

        Assert.False(
            await userManager.HasPasswordAsync(user));

        Assert.False(
            await userManager.CheckPasswordAsync(
                user,
                TestPassword));
    }
}
