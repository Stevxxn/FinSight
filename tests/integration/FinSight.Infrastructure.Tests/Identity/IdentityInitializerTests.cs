
using FinSight.Infrastructure.Identity.Constants;
using FinSight.Infrastructure.Identity.Initialization;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityInitializerTests
    : IdentityIntegrationTestBase
{
    public IdentityInitializerTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task Initialize_ShouldCreateRequiredRoles()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var initializer = scope.ServiceProvider
            .GetRequiredService<IdentityInitializer>();

        await initializer.InitializeAsync();

        await using var context = CreateDbContext();

        var roles = await context.Roles
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal(2, roles.Count);

        Assert.Contains(
            roles,
            role => role.Name == ApplicationRoles.User);

        Assert.Contains(
            roles,
            role => role.Name == ApplicationRoles.Admin);

        Assert.All(
            roles,
            role => Assert.NotEqual(Guid.Empty, role.Id));

        Assert.All(
            roles,
            role => Assert.Equal(
                role.Name!.ToUpperInvariant(),
                role.NormalizedName));
    }

    [Fact]
    public async Task Initialize_ShouldBeIdempotent()
    {
        await using var provider = CreateServiceProvider();

        await using (var scope = provider.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>();

            await initializer.InitializeAsync();
        }

        Dictionary<string, Guid> originalRoles;

        await using (var context = CreateDbContext())
        {
            originalRoles = await context.Roles
                .AsNoTracking()
                .ToDictionaryAsync(
                    role => role.Name!,
                    role => role.Id);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>();

            await initializer.InitializeAsync();
        }

        await using var verificationContext =
            CreateDbContext();

        var persistedRoles = await verificationContext.Roles
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal(2, persistedRoles.Count);

        Assert.All(
            persistedRoles,
            role => Assert.Equal(
                originalRoles[role.Name!],
                role.Id));
    }

    [Fact]
    public async Task Initialize_ShouldPreserveExistingRoles()
    {
        await using var provider = CreateServiceProvider();

        var existingRoleId = Guid.NewGuid();

        await using (var scope = provider.CreateAsyncScope())
        {
            var roleManager = scope.ServiceProvider
                .GetRequiredService<RoleManager<IdentityRole<Guid>>>();

            var existingRole = new IdentityRole<Guid>
            {
                Id = existingRoleId,
                Name = ApplicationRoles.User
            };

            var result = await roleManager.CreateAsync(
                existingRole);

            Assert.True(result.Succeeded);
        }

        await using (var scope = provider.CreateAsyncScope())
        {
            var initializer = scope.ServiceProvider
                .GetRequiredService<IdentityInitializer>();

            await initializer.InitializeAsync();
        }

        await using var context = CreateDbContext();

        var roles = await context.Roles
            .AsNoTracking()
            .ToListAsync();

        Assert.Equal(2, roles.Count);

        var userRole = Assert.Single(
            roles,
            role => role.Name == ApplicationRoles.User);

        Assert.Equal(existingRoleId, userRole.Id);

        Assert.Contains(
            roles,
            role => role.Name == ApplicationRoles.Admin);
    }

    [Fact]
    public async Task Initialize_ShouldNotCreateUsers()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var initializer = scope.ServiceProvider
            .GetRequiredService<IdentityInitializer>();

        await initializer.InitializeAsync();

        await using var context = CreateDbContext();

        Assert.Equal(
            2,
            await context.Roles.CountAsync());

        Assert.Equal(
            0,
            await context.Users.CountAsync());

        Assert.Equal(
            0,
            await context.Set<IdentityUserRole<Guid>>()
                .CountAsync());
    }
}
