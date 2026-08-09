using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker.Persistence;
using Attendance.Reader.Worker.Synchronization;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Reader.Worker.LocalApi;

public sealed class ReaderStatusService(
    IDbContextFactory<ReaderDbContext> dbContextFactory,
    ICardReader cardReader,
    ReaderQueueRepository queue,
    ReaderRosterRepository roster,
    ReaderSyncHealth syncHealth,
    TimeProvider clock,
    ILogger<ReaderStatusService> logger)
{
    public async Task<ReaderStatusSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var storageReady = false;
        try
        {
            await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            storageReady = await dbContext.Database.CanConnectAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Reader database readiness check failed");
        }

        var queueStatus = storageReady
            ? await queue.GetStatusAsync(cancellationToken)
            : new ReaderQueueStatus(0, 0, null, null);
        Persistence.RosterState? rosterState = null;
        if (storageReady)
        {
            try
            {
                rosterState = (await roster.GetAsync(null, 1, cancellationToken)).State;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Reader roster readiness check failed");
            }
        }
        var central = syncHealth.Central;
        var rosterHealth = syncHealth.Roster;
        var readerReady = cardReader.ConnectionState == ReaderConnectionState.Connected;
        return new(
            "Attendance.Reader.Worker",
            "1",
            storageReady && readerReady,
            storageReady,
            new ReaderStatusSnapshot.ReaderSnapshot(cardReader.Name, cardReader.ConnectionState.ToString()),
            new ReaderStatusSnapshot.QueueSnapshot(queueStatus.PendingCount, queueStatus.PendingManualCount, queueStatus.OldestPendingAt, queueStatus.OldestPendingAge),
            new ReaderStatusSnapshot.CentralSnapshot(central.State, central.LastSuccessUtc),
            new ReaderStatusSnapshot.RosterSnapshot(rosterHealth.State, rosterState?.Cursor, rosterState?.LastRefreshAtUtc, rosterState?.ExpiresAtUtc),
            clock.GetUtcNow());
    }
}

public sealed record ReaderStatusSnapshot(
    string Service,
    string ProtocolVersion,
    bool ReadyToRecord,
    bool StorageWritable,
    ReaderStatusSnapshot.ReaderSnapshot Reader,
    ReaderStatusSnapshot.QueueSnapshot Queue,
    ReaderStatusSnapshot.CentralSnapshot? Central,
    ReaderStatusSnapshot.RosterSnapshot? Roster,
    DateTimeOffset GeneratedAtUtc)
{
    public sealed record ReaderSnapshot(string Name, string State);
    public sealed record QueueSnapshot(int PendingCount, int PendingManualCount, DateTimeOffset? OldestPendingAt, TimeSpan? OldestPendingAge);
    public sealed record CentralSnapshot(string State, DateTimeOffset? LastSuccessfulSyncUtc);
    public sealed record RosterSnapshot(string State, string? Cursor, DateTimeOffset? LastRefreshAtUtc, DateTimeOffset? ExpiresAtUtc);
}
