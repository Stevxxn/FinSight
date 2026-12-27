
using FinSight.Infrastructure.Identity;
using FinSight.Infrastructure.Identity.Validators;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class IdentityConfigurationTests
    : IdentityIntegrationTestBase
{
    public IdentityConfigurationTests(
        PostgreSqlFixture fixture)
        : base(fixture)
    {
    }

    [Fact]
    public async Task PasswordPolicy_ShouldMatchRequirements()
    {
        await using var provider = CreateServiceProvider();

        var options = provider
            .GetRequiredService<IOptions<IdentityOptions>>()
            .Value;

        Assert.Equal(15, options.Password.RequiredLength);
        Assert.Equal(1, options.Password.RequiredUniqueChars);

        Assert.False(options.Password.RequireDigit);
        Assert.False(options.Password.RequireLowercase);
        Assert.False(options.Password.RequireUppercase);
        Assert.False(options.Password.RequireNonAlphanumeric);
    }

    [Fact]
    public async Task LockoutPolicy_ShouldMatchRequirements()
    {
        await using var provider = CreateServiceProvider();

        var options = provider
            .GetRequiredService<IOptions<IdentityOptions>>()
            .Value;

        Assert.True(options.Lockout.AllowedForNewUsers);

        Assert.Equal(
            5,
            options.Lockout.MaxFailedAccessAttempts);

        Assert.Equal(
            TimeSpan.FromMinutes(15),
            options.Lockout.DefaultLockoutTimeSpan);
    }

    [Fact]
    public async Task UserPolicy_ShouldRequireUniqueEmail()
    {
        await using var provider = CreateServiceProvider();

        var options = provider
            .GetRequiredService<IOptions<IdentityOptions>>()
            .Value;

        Assert.True(options.User.RequireUniqueEmail);

        Assert.False(options.SignIn.RequireConfirmedEmail);
        Assert.False(options.SignIn.RequireConfirmedAccount);
    }

    [Fact]
    public async Task IdentityServices_ShouldBeRegistered()
    {
        await using var provider = CreateServiceProvider();

        await using var scope = provider.CreateAsyncScope();

        var services = scope.ServiceProvider;

        Assert.NotNull(
            services.GetRequiredService<
                UserManager<ApplicationUser>>());

        Assert.NotNull(
            services.GetRequiredService<
                RoleManager<IdentityRole<Guid>>>());

        Assert.NotNull(
            services.GetRequiredService<
                SignInManager<ApplicationUser>>());

        Assert.NotNull(
            services.GetRequiredService<
                IPasswordHasher<ApplicationUser>>());

        Assert.NotNull(
            services.GetRequiredService<
                IDataProtectionProvider>());

        var validators = services.GetServices<
            IPasswordValidator<ApplicationUser>>();

        Assert.Contains(
            validators,
            validator =>
                validator is FinSightPasswordValidator);

        Assert.Contains(
            validators,
            validator =>
                validator is PasswordValidator<ApplicationUser>);
    }
}
