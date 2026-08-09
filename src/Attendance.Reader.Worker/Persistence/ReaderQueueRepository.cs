using Attendance.Contracts.Synchronization;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Reader.Worker.Persistence;

public sealed record ScanLease(Guid LeaseId, DateTimeOffset ExpiresAtUtc, IReadOnlyList<QueuedScanEvent> Events);

public sealed record ManualLease(Guid LeaseId, DateTimeOffset ExpiresAtUtc, IReadOnlyList<QueuedManualAttendance> Entries);

public sealed class ReaderQueueRepository(
    IDbContextFactory<ReaderDbContext> dbContextFactory,
    TimeProvider? timeProvider = null)
{
    private readonly TimeProvider clock = timeProvider ?? TimeProvider.System;

    public async Task<int> ReclaimExpiredLeasesAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var scans = await dbContext.QueuedScanEvents
            .Where(item => item.SyncStatus == QueuedScanStatus.InFlight && item.LeaseExpiresAtUtc <= now)
            .ToListAsync(cancellationToken);
        var manuals = await dbContext.QueuedManualAttendances
            .Where(item => item.SyncStatus == ManualAttendanceSyncStatus.InFlight && item.LeaseExpiresAtUtc <= now)
            .ToListAsync(cancellationToken);
        foreach (var scan in scans)
        {
            scan.SyncStatus = QueuedScanStatus.Pending;
            scan.LeaseId = null;
            scan.LeaseExpiresAtUtc = null;
            scan.NextAttemptAtUtc = now;
        }

        foreach (var manual in manuals)
        {
            manual.SyncStatus = ManualAttendanceSyncStatus.Pending;
            manual.LeaseId = null;
            manual.LeaseExpiresAtUtc = null;
            manual.NextAttemptAtUtc = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        return scans.Count + manuals.Count;
    }

    public async Task<ScanLease?> LeaseScansAsync(
        Guid terminalId,
        int batchSize,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        var now = clock.GetUtcNow();
        var leaseId = Guid.NewGuid();
        var expires = now.Add(leaseDuration);
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var events = await dbContext.QueuedScanEvents
            .Where(item => item.TerminalId == terminalId && item.SyncStatus == QueuedScanStatus.Pending)
            .OrderBy(item => item.TerminalSequence)
            .Take(Math.Min(batchSize * 4, 2_000))
            .ToListAsync(cancellationToken);
        events = events.Where(item => item.NextAttemptAtUtc is null || item.NextAttemptAtUtc.Value <= now).Take(batchSize).ToList();
        if (events.Count == 0)
        {
            return null;
        }

        foreach (var item in events)
        {
            item.SyncStatus = QueuedScanStatus.InFlight;
            item.LeaseId = leaseId;
            item.LeaseExpiresAtUtc = expires;
            item.LastAttemptAtUtc = now;
            item.AttemptCount++;
            item.NextAttemptAtUtc = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(leaseId, expires, events);
    }

    public async Task ApplyScanOutcomesAsync(
        Guid leaseId,
        IReadOnlyCollection<ScanEventSyncResult> results,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var ids = results.Select(result => result.EventId).ToArray();
        var events = await dbContext.QueuedScanEvents.Where(item => ids.Contains(item.Id)).ToListAsync(cancellationToken);
        foreach (var result in results)
        {
            var item = events.FirstOrDefault(candidate => candidate.Id == result.EventId && candidate.LeaseId == leaseId);
            if (item is null)
            {
                continue;
            }

            item.SyncStatus = result.Outcome switch
            {
                ScanEventSyncOutcome.Accepted => QueuedScanStatus.Accepted,
                ScanEventSyncOutcome.Duplicate => QueuedScanStatus.Duplicate,
                ScanEventSyncOutcome.Rejected => QueuedScanStatus.Rejected,
                ScanEventSyncOutcome.Conflict => QueuedScanStatus.Conflict,
                _ => QueuedScanStatus.Conflict
            };
            item.ServerReasonCode = result.ReasonCode;
            item.LeaseId = null;
            item.LeaseExpiresAtUtc = null;
            item.NextAttemptAtUtc = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReturnScansToPendingAsync(
        Guid leaseId,
        DateTimeOffset nextAttemptAtUtc,
        string? reasonCode,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var events = await dbContext.QueuedScanEvents.Where(item => item.LeaseId == leaseId && item.SyncStatus == QueuedScanStatus.InFlight).ToListAsync(cancellationToken);
        foreach (var item in events)
        {
            item.SyncStatus = QueuedScanStatus.Pending;
            item.ServerReasonCode = reasonCode;
            item.LeaseId = null;
            item.LeaseExpiresAtUtc = null;
            item.NextAttemptAtUtc = nextAttemptAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ManualLease?> LeaseManualEntriesAsync(
        Guid siteId,
        int batchSize,
        TimeSpan leaseDuration,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(batchSize);
        var now = clock.GetUtcNow();
        var leaseId = Guid.NewGuid();
        var expires = now.Add(leaseDuration);
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var entries = await dbContext.QueuedManualAttendances
            .Where(item => item.SiteId == siteId && item.SyncStatus == ManualAttendanceSyncStatus.Pending)
            .OrderBy(item => item.OccurredAt)
            .Take(Math.Min(batchSize * 4, 2_000))
            .ToListAsync(cancellationToken);
        entries = entries.Where(item => item.NextAttemptAtUtc is null || item.NextAttemptAtUtc.Value <= now).Take(batchSize).ToList();
        if (entries.Count == 0)
        {
            return null;
        }

        foreach (var item in entries)
        {
            item.SyncStatus = ManualAttendanceSyncStatus.InFlight;
            item.LeaseId = leaseId;
            item.LeaseExpiresAtUtc = expires;
            item.LastAttemptAtUtc = now;
            item.AttemptCount++;
            item.NextAttemptAtUtc = null;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(leaseId, expires, entries);
    }

    public async Task ApplyManualOutcomeAsync(
        Guid leaseId,
        Guid manualEntryId,
        bool accepted,
        bool duplicate,
        string? reasonCode,
        Guid? centralRecordId,
        CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var item = await dbContext.QueuedManualAttendances.SingleOrDefaultAsync(candidate => candidate.Id == manualEntryId && candidate.LeaseId == leaseId, cancellationToken);
        if (item is null)
        {
            return;
        }

        item.SyncStatus = accepted ? (duplicate ? ManualAttendanceSyncStatus.Duplicate : ManualAttendanceSyncStatus.Accepted) : ManualAttendanceSyncStatus.Rejected;
        item.ServerReasonCode = reasonCode;
        item.CentralRecordId = centralRecordId;
        item.LeaseId = null;
        item.LeaseExpiresAtUtc = null;
        item.NextAttemptAtUtc = null;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ReturnManualToPendingAsync(Guid leaseId, DateTimeOffset nextAttemptAtUtc, string? reasonCode, CancellationToken cancellationToken = default)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entries = await dbContext.QueuedManualAttendances.Where(item => item.LeaseId == leaseId && item.SyncStatus == ManualAttendanceSyncStatus.InFlight).ToListAsync(cancellationToken);
        foreach (var item in entries)
        {
            item.SyncStatus = ManualAttendanceSyncStatus.Pending;
            item.ServerReasonCode = reasonCode;
            item.LeaseId = null;
            item.LeaseExpiresAtUtc = null;
            item.NextAttemptAtUtc = nextAttemptAtUtc;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<ReaderQueueStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var pending = await dbContext.QueuedScanEvents.CountAsync(item => item.SyncStatus == QueuedScanStatus.Pending || item.SyncStatus == QueuedScanStatus.InFlight, cancellationToken);
        var manualPending = await dbContext.QueuedManualAttendances.CountAsync(item => item.SyncStatus == ManualAttendanceSyncStatus.Pending || item.SyncStatus == ManualAttendanceSyncStatus.InFlight, cancellationToken);
        var oldest = await dbContext.QueuedScanEvents.Where(item => item.SyncStatus == QueuedScanStatus.Pending || item.SyncStatus == QueuedScanStatus.InFlight).OrderBy(item => item.OccurredAt).Select(item => (DateTimeOffset?)item.OccurredAt).FirstOrDefaultAsync(cancellationToken);
        return new(pending, manualPending, oldest, oldest is null ? null : now - oldest.Value);
    }
}

public sealed record ReaderQueueStatus(int PendingCount, int PendingManualCount, DateTimeOffset? OldestPendingAt, TimeSpan? OldestPendingAge);
