using System.Runtime.CompilerServices;
using Attendance.Reader.Abstractions;

namespace Attendance.Reader.Worker;

internal sealed class NoOpCardReader(ILogger<NoOpCardReader> logger) : ICardReader
{
    public string Name => "Unconfigured PC/SC reader";

    public ReaderConnectionState ConnectionState => ReaderConnectionState.Disconnected;

    public async IAsyncEnumerable<CardObservation> WatchAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        logger.LogWarning("No physical card-reader adapter is configured");
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        yield break;
    }
}
