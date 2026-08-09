using Attendance.Reader.Abstractions;

namespace Attendance.Reader.Worker;

public sealed class CardReaderWorker(
    ICardReader cardReader,
    ILogger<CardReaderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("Starting card reader adapter {ReaderName}", cardReader.Name);

        await foreach (var observation in cardReader.WatchAsync(stoppingToken))
        {
            // Persistence, local publication, and synchronization are separate use cases;
            // hardware callbacks must not own business transactions.
            logger.LogInformation(
                "Observed a card on {ReaderName} at {ObservedAt}",
                observation.ReaderName,
                observation.ObservedAt);
        }
    }
}
