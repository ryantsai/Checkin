using System.Threading.Channels;

namespace Attendance.Reader.Worker.Synchronization;

public sealed class RosterSyncCoordinator
{
    private readonly Channel<bool> requests = Channel.CreateUnbounded<bool>(new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public void RequestSync() => requests.Writer.TryWrite(true);

    public ValueTask<bool> WaitAsync(CancellationToken cancellationToken) => requests.Reader.WaitToReadAsync(cancellationToken);

    public bool ConsumeRequest() => requests.Reader.TryRead(out _);
}
