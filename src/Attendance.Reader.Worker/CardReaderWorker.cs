using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker.Scanning;

namespace Attendance.Reader.Worker;

public sealed class CardReaderWorker(
    ICardReader cardReader,
    IScanRecorder scanRecorder,
    ILogger<CardReaderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Starting card reader adapter {ReaderName}", cardReader.Name);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await foreach (var observation in cardReader.WatchAsync(stoppingToken))
                {
                    var result = await scanRecorder.RecordObservationAsync(observation, stoppingToken);
                    if (!result.IsStoredLocally && !result.IsDuplicate)
                    {
                        logger.LogError("Card observation could not be stored locally: {FailureCode}", result.FailureCode);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Card reader adapter stopped; retrying after reconnect delay");
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
        }
    }
}
