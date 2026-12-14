using FlowPact.Application.Diagrams;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FlowPact.Infrastructure.Background;

public sealed class ExpiredDiagramCleanupWorker(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<ExpiredDiagramCleanupWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = ParseIntervalMinutes(configuration);
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var maintenance = scope.ServiceProvider.GetRequiredService<DiagramMaintenanceService>();
                var purged = await maintenance.PurgeExpiredAsync(stoppingToken);
                if (purged > 0)
                {
                    logger.LogInformation(
                        "已物理清理 {Count} 张超过 30 天保留期的回收站图。",
                        purged);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "回收站到期清理任务执行失败。");
            }
        }
    }

    private static double ParseIntervalMinutes(IConfiguration configuration)
    {
        var raw = configuration["Maintenance:CleanupIntervalMinutes"];
        if (double.TryParse(
                raw,
                System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture,
                out var minutes)
            && minutes > 0)
        {
            return minutes;
        }

        return 15;
    }
}
