using Attendance.Application.Attendance;
using Attendance.Domain.Attendance;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

/// <summary>
/// Replays the immutable input set in a stable order after replacing only the
/// derived projection rows. Raw scans, manual entries, adjustments, and audit
/// records are never modified by a rebuild.
/// </summary>
public sealed class SqlAttendanceProjectionRebuilder(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    SqlAttendanceDerivationService derivationService,
    TimeProvider timeProvider) : IAttendanceProjectionRebuilder
{
    public async Task<AttendanceProjectionRebuildResult> RebuildAsync(
        AttendanceProjectionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        if (scope.FromUtc is not null && scope.ToUtc is not null && scope.ToUtc <= scope.FromUtc)
        {
            throw new ArgumentException("The projection end must be after the start.", nameof(scope));
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var rawQuery = dbContext.RawScanEvents.AsNoTracking().AsQueryable();
        if (scope.SiteId is not null)
        {
            rawQuery = rawQuery.Where(x => x.SiteId == scope.SiteId.Value);
        }

        if (scope.FromUtc is not null)
        {
            rawQuery = rawQuery.Where(x => x.OccurredAt >= scope.FromUtc.Value.ToUniversalTime());
        }

        if (scope.ToUtc is not null)
        {
            rawQuery = rawQuery.Where(x => x.OccurredAt < scope.ToUtc.Value.ToUniversalTime());
        }

        if (scope.ProjectionKey is not null)
        {
            rawQuery = rawQuery.Where(x => x.Id == scope.ProjectionKey.Value);
        }

        if (scope.EmployeeId is not null)
        {
            var employeeCardIds = dbContext.CardAssignments.AsNoTracking()
                .Where(x => x.EmployeeId == scope.EmployeeId.Value)
                .Select(x => new { x.CardIdentifier, x.SiteId });
            rawQuery = rawQuery.Join(
                employeeCardIds,
                scan => new { scan.CardIdentifier, scan.SiteId },
                assignment => new { assignment.CardIdentifier, assignment.SiteId },
                (scan, _) => scan);
        }

        var rawEvents = await rawQuery
            .OrderBy(x => x.OccurredAt)
            .ThenBy(x => x.TerminalId)
            .ThenBy(x => x.TerminalSequence)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var manualQuery = dbContext.ManualAttendanceEntries.AsNoTracking().AsQueryable();
        if (scope.EmployeeId is not null)
        {
            manualQuery = manualQuery.Where(x => x.EmployeeId == scope.EmployeeId.Value);
        }

        if (scope.SiteId is not null)
        {
            manualQuery = manualQuery.Where(x => x.SiteId == scope.SiteId.Value);
        }

        if (scope.FromUtc is not null)
        {
            manualQuery = manualQuery.Where(x => x.OccurredAt >= scope.FromUtc.Value.ToUniversalTime());
        }

        if (scope.ToUtc is not null)
        {
            manualQuery = manualQuery.Where(x => x.OccurredAt < scope.ToUtc.Value.ToUniversalTime());
        }

        var manualEntries = await manualQuery
            .OrderBy(x => x.OccurredAt)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);

        var rawIds = rawEvents.Select(x => x.Id).ToHashSet();
        var manualIds = manualEntries.Select(x => x.Id).ToHashSet();
        var sessionIds = await dbContext.AttendanceSessionEvents
            .Where(x => (x.RawScanEventId != null && rawIds.Contains(x.RawScanEventId.Value)) ||
                        (x.ManualEntryId != null && manualIds.Contains(x.ManualEntryId.Value)))
            .Select(x => x.SessionId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var projectionEvents = await dbContext.AttendanceSessionEvents
            .Where(x => sessionIds.Contains(x.SessionId))
            .ToListAsync(cancellationToken);
        dbContext.AttendanceSessionEvents.RemoveRange(projectionEvents);
        var sessions = await dbContext.AttendanceSessions
            .Where(x => sessionIds.Contains(x.Id))
            .ToListAsync(cancellationToken);
        dbContext.AttendanceSessions.RemoveRange(sessions);
        var exceptions = await dbContext.AttendanceExceptions
            .Where(x => (x.RawScanEventId != null && rawIds.Contains(x.RawScanEventId.Value)) ||
                        (scope.EmployeeId != null && x.EmployeeId == scope.EmployeeId.Value) ||
                        (scope.SiteId != null && x.SiteId == scope.SiteId.Value &&
                         (scope.FromUtc == null || x.CreatedAtUtc >= scope.FromUtc.Value) &&
                         (scope.ToUtc == null || x.CreatedAtUtc < scope.ToUtc.Value)))
            .ToListAsync(cancellationToken);
        dbContext.AttendanceExceptions.RemoveRange(exceptions);

        // A work item is durable input state. Requeue selected events without
        // touching the raw event rows so a later retry can still process them.
        var existingWorkItems = await dbContext.AttendanceProjectionWorkItems
            .Where(x => rawIds.Contains(x.RawScanEventId))
            .ToDictionaryAsync(x => x.RawScanEventId, cancellationToken);
        foreach (var rawEvent in rawEvents)
        {
            if (existingWorkItems.TryGetValue(rawEvent.Id, out var workItem))
            {
                workItem.ReleaseLease(timeProvider.GetUtcNow());
            }
            else
            {
                dbContext.AttendanceProjectionWorkItems.Add(AttendanceProjectionWorkItem.Queue(rawEvent.Id, timeProvider.GetUtcNow()));
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (var rawEvent in rawEvents)
        {
            await derivationService.DeriveFromScanAsync(rawEvent, cancellationToken);
        }

        foreach (var manualEntry in manualEntries)
        {
            await derivationService.DeriveFromManualAsync(manualEntry.Id, cancellationToken);
        }

        await using var resultContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var resultRawIds = rawEvents.Select(x => x.Id).ToHashSet();
        var resultManualIds = manualEntries.Select(x => x.Id).ToHashSet();
        var rebuiltSessionIds = await resultContext.AttendanceSessionEvents
            .Where(x => (x.RawScanEventId != null && resultRawIds.Contains(x.RawScanEventId.Value)) ||
                        (x.ManualEntryId != null && resultManualIds.Contains(x.ManualEntryId.Value)))
            .Select(x => x.SessionId)
            .Distinct()
            .ToListAsync(cancellationToken);
        var sessionCount = rebuiltSessionIds.Count;
        var exceptionCount = await resultContext.AttendanceExceptions.CountAsync(
            x => (x.RawScanEventId != null && resultRawIds.Contains(x.RawScanEventId.Value)) ||
                 (scope.EmployeeId != null && x.EmployeeId == scope.EmployeeId.Value), cancellationToken);
        return new AttendanceProjectionRebuildResult(
            rawEvents.Count,
            manualEntries.Count,
            sessionCount,
            exceptionCount,
            timeProvider.GetUtcNow());
    }
}
