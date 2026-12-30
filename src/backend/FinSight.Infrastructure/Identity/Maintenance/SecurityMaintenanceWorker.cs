using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinSight.Infrastructure.Identity.Maintenance;

public sealed class SecurityMaintenanceWorker(
    IServiceScopeFactory scopeFactory,
    SecurityMaintenanceSettings settings,
    TimeProvider timeProvider,
    ILogger<SecurityMaintenanceWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        if (!settings.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(
            TimeSpan.FromMinutes(settings.IntervalMinutes),
            timeProvider);

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope =
                        scopeFactory.CreateAsyncScope();

                    var service = scope.ServiceProvider
                        .GetRequiredService<SecurityMaintenanceService>();

                    var result = await service.RunAsync(stoppingToken);

                    logger.LogInformation(
                        "Security maintenance completed. " +
                        "Challenges: {Challenges}, Sessions: {Sessions}, " +
                        "Tokens: {Tokens}, Events: {Events}.",
                        result.DeletedGoogleChallenges,
                        result.DeletedSessions,
                        result.DeletedRefreshTokens,
                        result.DeletedSecurityEvents);
                }
                catch (OperationCanceledException)
                    when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception exception)
                {
                    logger.LogError(
                        "Security maintenance failed. Type: {ExceptionType}",
                        exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException)
            when (stoppingToken.IsCancellationRequested)
        {
        }
    }
}
