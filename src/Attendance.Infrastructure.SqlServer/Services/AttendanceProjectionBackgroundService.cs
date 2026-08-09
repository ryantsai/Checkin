using Attendance.Application.Attendance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Attendance.Infrastructure.SqlServer.Services;

/// <summary>
/// Continuously drains the durable projection work table. The queue remains
/// authoritative across process restarts; this service only leases and retries
/// work and can be stopped safely through the host cancellation token.
/// </summary>
public sealed class AttendanceProjectionBackgroundService(
    IServiceScopeFactory scopeFactory,
    AttendanceProjectionWorkerOptions options,
    ILogger<AttendanceProjectionBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.PollInterval <= TimeSpan.Zero ? TimeSpan.FromSeconds(5) : options.PollInterval;
        var batchSize = Math.Clamp(options.BatchSize, 1, 500);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var reconciler = scope.ServiceProvider.GetRequiredService<IAttendanceProjectionReconciler>();
                var processed = await reconciler.ProcessPendingAsync(batchSize, stoppingToken);
                if (processed == 0)
                {
                    await Task.Delay(interval, stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Attendance projection worker iteration failed; retrying.");
                try
                {
                    await Task.Delay(interval, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }
}
