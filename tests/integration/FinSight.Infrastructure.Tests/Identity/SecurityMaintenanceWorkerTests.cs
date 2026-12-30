using FinSight.Infrastructure.Identity.Administration;
using FinSight.Infrastructure.Identity.Maintenance;
using FinSight.Infrastructure.Persistence;
using FinSight.Infrastructure.Tests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FinSight.Infrastructure.Tests.Identity;

[Collection(PostgreSqlCollection.Name)]
public sealed class SecurityMaintenanceWorkerTests(
    PostgreSqlFixture fixture)
    : IntegrationTestBase(fixture)
{
    private static readonly DateTimeOffset Now =
        new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private ServiceProvider CreateProvider(
        FakeTimeProvider clock,
        bool enabled)
    {
        var services = new ServiceCollection();

        services.AddLogging();

        services.AddSingleton<TimeProvider>(clock);

        services.AddSingleton(new SecurityMaintenanceSettings
        {
            Enabled = enabled,
            IntervalMinutes = 60,
            SessionRetentionDays = 30,
            SecurityEventRetentionDays = 90,
            BatchSize = 100
        });

        services.AddDbContext<FinSightDbContext>(options =>
            options.UseNpgsql(Fixture.GetConnectionString()));

        services.AddScoped<SecurityMaintenanceService>();
        services.AddHostedService<SecurityMaintenanceWorker>();

        return services.BuildServiceProvider(
            new ServiceProviderOptions
            {
                ValidateScopes = true,
                ValidateOnBuild = true
            });
    }

    private async Task AddExpiredEventAsync()
    {
        await using var context = CreateDbContext();

        context.AdministrativeSecurityEvents.Add(
            new AdministrativeSecurityEvent(
                null,
                null,
                "ListUsers",
                401,
                Now.UtcDateTime.AddDays(-100)));

        await context.SaveChangesAsync();
    }

    private async Task<int> CountEventsAsync()
    {
        await using var context = CreateDbContext();

        return await context.AdministrativeSecurityEvents
            .CountAsync();
    }

    private async Task WaitForEventCountAsync(int expected)
    {
        using var timeout = new CancellationTokenSource(
            TimeSpan.FromSeconds(10));

        while (await CountEventsAsync() != expected)
        {
            await Task.Delay(25, timeout.Token);
        }
    }

    [Fact]
    public async Task DisabledWorker_PreservesData()
    {
        await AddExpiredEventAsync();

        var clock = new FakeTimeProvider(Now);

        await using var provider =
            CreateProvider(clock, enabled: false);

        var worker = Assert.IsType<SecurityMaintenanceWorker>(
            provider.GetRequiredService<IHostedService>());

        await worker.StartAsync(CancellationToken.None);

        try
        {
            await worker.ExecuteTask!
                .WaitAsync(TimeSpan.FromSeconds(5));

            clock.Advance(TimeSpan.FromHours(24));

            Assert.Equal(1, await CountEventsAsync());
        }
        finally
        {
            await worker.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task EnabledWorker_ExecutesPeriodically()
    {
        await AddExpiredEventAsync();

        var clock = new FakeTimeProvider(Now);

        await using var provider =
            CreateProvider(clock, enabled: true);

        var worker = Assert.IsType<SecurityMaintenanceWorker>(
            provider.GetRequiredService<IHostedService>());

        await worker.StartAsync(CancellationToken.None);

        try
        {
            // Allow BackgroundService to initialize its timer.
            // Advance incrementally until the first execution.
            for (var attempt = 0; attempt < 100; attempt++)
            {
                Assert.False(worker.ExecuteTask!.IsCompleted);

                await Task.Delay(10);
            }

            Assert.Equal(1, await CountEventsAsync());

            clock.Advance(TimeSpan.FromMinutes(59));

            Assert.Equal(1, await CountEventsAsync());

            clock.Advance(TimeSpan.FromMinutes(1));

            await WaitForEventCountAsync(0);

            await AddExpiredEventAsync();

            clock.Advance(TimeSpan.FromHours(1));

            await WaitForEventCountAsync(0);
        }
        finally
        {
            using var timeout = new CancellationTokenSource(
                TimeSpan.FromSeconds(10));

            await worker.StopAsync(timeout.Token);
        }

        Assert.True(worker.ExecuteTask!.IsCompleted);
    }
}
