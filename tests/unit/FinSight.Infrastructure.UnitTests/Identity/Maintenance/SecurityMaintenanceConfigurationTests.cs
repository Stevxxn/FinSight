using FinSight.Infrastructure.Identity.Maintenance;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace FinSight.Infrastructure.UnitTests.Identity.Maintenance;

public sealed class SecurityMaintenanceConfigurationTests
{
    [Fact]
    public void DefaultSettings_AreRegistered()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder().Build();

        services.AddFinSightSecurityMaintenance(configuration);

        using var provider = services.BuildServiceProvider();

        var settings = provider
            .GetRequiredService<SecurityMaintenanceSettings>();

        Assert.False(settings.Enabled);
        Assert.Equal(60, settings.IntervalMinutes);
        Assert.Equal(30, settings.SessionRetentionDays);
        Assert.Equal(90, settings.SecurityEventRetentionDays);
        Assert.Equal(100, settings.BatchSize);
    }

    [Fact]
    public void CustomSettings_AreBound()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SecurityMaintenance:Enabled"] = "false",
                ["SecurityMaintenance:IntervalMinutes"] = "120",
                ["SecurityMaintenance:SessionRetentionDays"] = "45",
                ["SecurityMaintenance:SecurityEventRetentionDays"] = "180",
                ["SecurityMaintenance:BatchSize"] = "50"
            })
            .Build();

        var services = new ServiceCollection();

        services.AddFinSightSecurityMaintenance(configuration);

        using var provider = services.BuildServiceProvider();

        var settings = provider
            .GetRequiredService<SecurityMaintenanceSettings>();

        Assert.False(settings.Enabled);
        Assert.Equal(120, settings.IntervalMinutes);
        Assert.Equal(45, settings.SessionRetentionDays);
        Assert.Equal(180, settings.SecurityEventRetentionDays);
        Assert.Equal(50, settings.BatchSize);
    }

    [Fact]
    public void MaintenanceDependencies_AreRegistered()
    {
        var services = new ServiceCollection();

        services.AddFinSightSecurityMaintenance(
            new ConfigurationBuilder().Build());

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType ==
                typeof(SecurityMaintenanceService) &&
            descriptor.Lifetime == ServiceLifetime.Scoped);

        Assert.Contains(services, descriptor =>
            descriptor.ServiceType == typeof(IHostedService) &&
            descriptor.ImplementationType ==
                typeof(SecurityMaintenanceWorker) &&
            descriptor.Lifetime == ServiceLifetime.Singleton);

        using var provider = services.BuildServiceProvider();

        Assert.Same(
            TimeProvider.System,
            provider.GetRequiredService<TimeProvider>());
    }

    [Fact]
    public void InvalidSettings_AreRejected()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["SecurityMaintenance:BatchSize"] = "0"
            })
            .Build();

        var services = new ServiceCollection();

        Assert.Throws<InvalidOperationException>(() =>
            services.AddFinSightSecurityMaintenance(configuration));
    }

    [Fact]
    public void ExistingTimeProvider_IsPreserved()
    {
        var services = new ServiceCollection();
        var clock = new CustomTimeProvider();

        services.AddSingleton<TimeProvider>(clock);

        services.AddFinSightSecurityMaintenance(
            new ConfigurationBuilder().Build());

        using var provider = services.BuildServiceProvider();

        Assert.Same(
            clock,
            provider.GetRequiredService<TimeProvider>());
    }

    private sealed class CustomTimeProvider : TimeProvider;
}
