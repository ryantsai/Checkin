using System.Runtime.CompilerServices;
using Attendance.Reader.Abstractions;

namespace Attendance.Reader.Pcsc;

/// <summary>
/// PC/SC seam deliberately reports unavailable until a reader model and library are qualified.
/// No vendor types cross the abstraction boundary.
/// </summary>
public sealed class UnavailablePcscReader : ICardReader
{
    public string Name => "PC/SC adapter (not qualified)";

    public ReaderConnectionState ConnectionState => ReaderConnectionState.Disconnected;

    public async IAsyncEnumerable<CardObservation> WatchAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        yield break;
    }
}
