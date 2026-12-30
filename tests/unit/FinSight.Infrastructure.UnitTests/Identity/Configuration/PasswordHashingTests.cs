using FinSight.Infrastructure;
using FinSight.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace FinSight.Infrastructure.UnitTests.Identity.Configuration;

public sealed class PasswordHashingTests
{
    private const string TestPassword =
        "Synthetic password for hashing tests 2027!";

    private static ServiceProvider CreateProvider()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Host=localhost;Database=finsight_test;Username=test"
            })
            .Build();

        var services = new ServiceCollection();

        services.AddLogging();
        services.AddInfrastructure(configuration);

        return services.BuildServiceProvider();
    }

    [Fact]
    public void PasswordHasher_UsesConfiguredSecuritySettings()
    {
        using var provider = CreateProvider();

        var options = provider
            .GetRequiredService<IOptions<PasswordHasherOptions>>()
            .Value;

        Assert.Equal(
            PasswordHasherCompatibilityMode.IdentityV3,
            options.CompatibilityMode);

        Assert.Equal(210_000, options.IterationCount);
    }

    [Fact]
    public void SamePassword_ProducesDifferentHashes()
    {
        using var provider = CreateProvider();
        using var scope = provider.CreateScope();

        var hasher = scope.ServiceProvider
            .GetRequiredService<IPasswordHasher<ApplicationUser>>();

        var user = new ApplicationUser();

        var first = hasher.HashPassword(user, TestPassword);
        var second = hasher.HashPassword(user, TestPassword);

        Assert.NotEqual(first, second);

        Assert.Equal(
            PasswordVerificationResult.Success,
            hasher.VerifyHashedPassword(
                user, first, TestPassword));

        Assert.Equal(
            PasswordVerificationResult.Success,
            hasher.VerifyHashedPassword(
                user, second, TestPassword));
    }

    [Fact]
    public void IncorrectPassword_IsRejected()
    {
        using var provider = CreateProvider();
        using var scope = provider.CreateScope();

        var hasher = scope.ServiceProvider
            .GetRequiredService<IPasswordHasher<ApplicationUser>>();

        var user = new ApplicationUser();

        var hash = hasher.HashPassword(user, TestPassword);

        Assert.Equal(
            PasswordVerificationResult.Failed,
            hasher.VerifyHashedPassword(
                user, hash, "Incorrect password"));
    }

    [Fact]
    public void PreviousHash_RequiresRehashAfterVerification()
    {
        using var provider = CreateProvider();
        using var scope = provider.CreateScope();

        var currentHasher = scope.ServiceProvider
            .GetRequiredService<IPasswordHasher<ApplicationUser>>();

        var previousHasher =
            new PasswordHasher<ApplicationUser>(
                Options.Create(new PasswordHasherOptions
                {
                    CompatibilityMode =
                        PasswordHasherCompatibilityMode.IdentityV3,

                    IterationCount = 100_000
                }));

        var user = new ApplicationUser();

        var previousHash =
            previousHasher.HashPassword(user, TestPassword);

        Assert.Equal(
            PasswordVerificationResult.SuccessRehashNeeded,
            currentHasher.VerifyHashedPassword(
                user, previousHash, TestPassword));

        var updatedHash =
            currentHasher.HashPassword(user, TestPassword);

        Assert.Equal(
            PasswordVerificationResult.Success,
            currentHasher.VerifyHashedPassword(
                user, updatedHash, TestPassword));
    }
}