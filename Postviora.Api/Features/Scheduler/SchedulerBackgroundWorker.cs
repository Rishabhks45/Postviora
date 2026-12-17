namespace Postviora.Api.Features.Scheduler;

public class SchedulerBackgroundWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<SchedulerBackgroundWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Postviora Automatic Post Scheduler background worker initialized.");

        // Initial brief pause before first poll
        await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var schedulerService = scope.ServiceProvider.GetRequiredService<SchedulerService>();

                

                if (await schedulerService.IsAutomaticDispatchDueAsync(stoppingToken))
                {
                    logger.LogInformation("Scheduled interval reached. Executing automatic queue dispatch...");
                    var result = await schedulerService.ProcessNextQueueItemAsync(null, null, stoppingToken);

                    if (result.Success)
                    {
                        logger.LogInformation("Automatic post dispatched successfully: {Message}", result.Message);
                    }
                    else if (result.WasDuplicateSkipped)
                    {
                        logger.LogInformation("Automatic scheduler skipped duplicate item: {Message}", result.Message);
                    }
                    else
                    {
                        logger.LogWarning("Automatic scheduler dispatch completed with notice: {Message}", result.Message);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error in Scheduler background worker loop.");
            }

            // Check every 60 seconds
            await Task.Delay(TimeSpan.FromSeconds(60), stoppingToken);
        }

        logger.LogInformation("Postviora Automatic Post Scheduler background worker stopped.");
    }
}
