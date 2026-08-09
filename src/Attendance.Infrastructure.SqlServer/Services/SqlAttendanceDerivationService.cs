using Attendance.Application.Attendance;
using Attendance.Domain.Attendance;
using Attendance.Domain.ScanEvents;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlAttendanceDerivationService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : IAttendanceDerivationService
{
    public async Task DeriveFromScanAsync(RawScanEvent scanEvent, CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var workItem = await dbContext.AttendanceProjectionWorkItems
            .SingleOrDefaultAsync(x => x.RawScanEventId == scanEvent.Id, cancellationToken);

        // Projection delivery is at-least-once. A retry after a successful save must
        // not create another exception or session contribution for the same immutable
        // scan event.
        var alreadyProjected = await dbContext.AttendanceSessionEvents
            .AnyAsync(x => x.RawScanEventId == scanEvent.Id, cancellationToken)
            || await dbContext.AttendanceExceptions
                .AnyAsync(x => x.RawScanEventId == scanEvent.Id, cancellationToken);
        if (alreadyProjected)
        {
            if (workItem is not null && workItem.Status != AttendanceProjectionWorkStatus.Completed)
            {
                workItem.MarkCompleted(timeProvider.GetUtcNow());
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            return;
        }

        workItem?.MarkAttempt(timeProvider.GetUtcNow());
        var assignment = await dbContext.CardAssignments.AsNoTracking()
            .Where(x => x.CardIdentifier == scanEvent.CardIdentifier && x.SiteId == scanEvent.SiteId &&
                        x.EffectiveFromUtc <= scanEvent.OccurredAt.ToUniversalTime() &&
                        (x.EffectiveToUtc == null || x.EffectiveToUtc > scanEvent.OccurredAt.ToUniversalTime()))
            .OrderByDescending(x => x.EffectiveFromUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (assignment is null)
        {
            dbContext.AttendanceExceptions.Add(AttendanceException.ForScan(
                Guid.NewGuid(), scanEvent.Id, null, scanEvent.SiteId, "UnknownCard", "No effective card assignment.", timeProvider.GetUtcNow()));
            await CompleteScanProjectionAsync(dbContext, workItem, cancellationToken);
            return;
        }

        var employee = await dbContext.Employees.AsNoTracking().SingleOrDefaultAsync(x => x.Id == assignment.EmployeeId, cancellationToken);
        if (employee is null || !employee.IsActive)
        {
            dbContext.AttendanceExceptions.Add(AttendanceException.ForScan(
                Guid.NewGuid(), scanEvent.Id, assignment.EmployeeId, scanEvent.SiteId, "InactiveEmployee", "Employee is inactive at ingestion.", timeProvider.GetUtcNow()));
            await CompleteScanProjectionAsync(dbContext, workItem, cancellationToken);
            return;
        }

        var siteAssignment = await dbContext.EmployeeSiteAssignments.AsNoTracking().AnyAsync(
            x => x.EmployeeId == assignment.EmployeeId && x.SiteId == scanEvent.SiteId &&
                 x.EffectiveFromUtc <= scanEvent.OccurredAt.ToUniversalTime() &&
                 (x.EffectiveToUtc == null || x.EffectiveToUtc > scanEvent.OccurredAt.ToUniversalTime()),
            cancellationToken);
        if (!siteAssignment)
        {
            dbContext.AttendanceExceptions.Add(AttendanceException.ForScan(
                Guid.NewGuid(), scanEvent.Id, assignment.EmployeeId, scanEvent.SiteId, "EmployeeSiteMismatch", "Employee was not assigned to the site at event time.", timeProvider.GetUtcNow()));
            await CompleteScanProjectionAsync(dbContext, workItem, cancellationToken);
            return;
        }

        var policy = await dbContext.AttendancePolicies.AsNoTracking()
            .Where(x => x.SiteId == scanEvent.SiteId && x.IsActive)
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken);
        if (policy is null || policy.Mode != AttendancePolicyMode.AutomaticToggle)
        {
            dbContext.AttendanceExceptions.Add(AttendanceException.ForScan(
                Guid.NewGuid(), scanEvent.Id, assignment.EmployeeId, scanEvent.SiteId, "PolicyRequiresAction", "Card presentation has no explicit direction under the active policy.", timeProvider.GetUtcNow()));
            await CompleteScanProjectionAsync(dbContext, workItem, cancellationToken);
            return;
        }

        var prior = await dbContext.RawScanEvents.AsNoTracking()
            .Where(x => x.SiteId == scanEvent.SiteId && x.OccurredAt < scanEvent.OccurredAt)
            .OrderByDescending(x => x.OccurredAt)
            .ThenByDescending(x => x.TerminalSequence)
            .Take(50)
            .ToListAsync(cancellationToken);
        foreach (var candidate in prior)
        {
            var candidateAssignment = await dbContext.CardAssignments.AsNoTracking()
                .FirstOrDefaultAsync(x => x.CardIdentifier == candidate.CardIdentifier && x.SiteId == candidate.SiteId &&
                                          x.EffectiveFromUtc <= candidate.OccurredAt.ToUniversalTime() &&
                                          (x.EffectiveToUtc == null || x.EffectiveToUtc > candidate.OccurredAt.ToUniversalTime()), cancellationToken);
            if (candidateAssignment?.EmployeeId == assignment.EmployeeId &&
                scanEvent.OccurredAt.ToUniversalTime() - candidate.OccurredAt.ToUniversalTime() <= policy.DuplicateWindow)
            {
                dbContext.AttendanceExceptions.Add(AttendanceException.ForScan(
                    Guid.NewGuid(), scanEvent.Id, assignment.EmployeeId, scanEvent.SiteId, "DuplicateObservation", "Observation occurred inside the duplicate window.", timeProvider.GetUtcNow()));
                await CompleteScanProjectionAsync(dbContext, workItem, cancellationToken);
                return;
            }
        }

        var openSession = await dbContext.AttendanceSessions
            .Where(x => x.EmployeeId == assignment.EmployeeId && x.SiteId == scanEvent.SiteId && x.Status == AttendanceSessionStatus.Open)
            .OrderByDescending(x => x.StartUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (openSession is null)
        {
            openSession = AttendanceSession.Open(
                Guid.NewGuid(), assignment.EmployeeId, scanEvent.SiteId, scanEvent.OccurredAt, policy.Id, policy.Version, timeProvider.GetUtcNow(), "Card");
            dbContext.AttendanceSessions.Add(openSession);
        }
        else if (scanEvent.OccurredAt.ToUniversalTime() < openSession.StartUtc)
        {
            openSession.MarkException("OutOfOrder", timeProvider.GetUtcNow());
        }
        else
        {
            openSession.Complete(scanEvent.OccurredAt, timeProvider.GetUtcNow());
        }

        dbContext.AttendanceSessionEvents.Add(AttendanceSessionEvent.FromRaw(Guid.NewGuid(), openSession.Id, scanEvent.Id, timeProvider.GetUtcNow()));
        await CompleteScanProjectionAsync(dbContext, workItem, cancellationToken);
    }

    public async Task DeriveFromManualAsync(Guid manualEntryId, CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var entry = await dbContext.ManualAttendanceEntries.AsNoTracking().SingleOrDefaultAsync(x => x.Id == manualEntryId, cancellationToken)
            ?? throw new InvalidOperationException("manual_entry_not_found");

        // A manual entry has a client-supplied stable identifier. If a caller retries
        // derivation after the first projection committed, the unique provenance row
        // is already authoritative and the operation is a no-op.
        if (await dbContext.AttendanceSessionEvents.AnyAsync(x => x.ManualEntryId == entry.Id, cancellationToken))
        {
            return;
        }

        var policy = await dbContext.AttendancePolicies.AsNoTracking()
            .Where(x => x.SiteId == entry.SiteId && x.IsActive)
            .OrderByDescending(x => x.Version)
            .FirstOrDefaultAsync(cancellationToken);
        if (policy is null)
        {
            dbContext.AttendanceExceptions.Add(AttendanceException.ForEmployee(
                Guid.NewGuid(), entry.EmployeeId, entry.SiteId, "PolicyMissing", "No active attendance policy exists.", timeProvider.GetUtcNow()));
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var openSession = await dbContext.AttendanceSessions
            .Where(x => x.EmployeeId == entry.EmployeeId && x.SiteId == entry.SiteId && x.Status == AttendanceSessionStatus.Open)
            .OrderByDescending(x => x.StartUtc)
            .FirstOrDefaultAsync(cancellationToken);
        if (entry.Action == AttendanceAction.CheckIn)
        {
            if (openSession is not null)
            {
                dbContext.AttendanceExceptions.Add(AttendanceException.ForEmployee(
                    Guid.NewGuid(), entry.EmployeeId, entry.SiteId, "ConsecutiveCheckIn", "An open session already exists.", timeProvider.GetUtcNow()));
            }
            else
            {
                openSession = AttendanceSession.Open(
                    Guid.NewGuid(), entry.EmployeeId, entry.SiteId, entry.OccurredAt, policy.Id, policy.Version, timeProvider.GetUtcNow(), "Manual");
                dbContext.AttendanceSessions.Add(openSession);
            }
        }
        else if (openSession is null)
        {
            dbContext.AttendanceExceptions.Add(AttendanceException.ForEmployee(
                Guid.NewGuid(), entry.EmployeeId, entry.SiteId, "MissingCheckIn", "No open session exists for check-out.", timeProvider.GetUtcNow()));
        }
        else if (entry.OccurredAt < openSession.StartUtc)
        {
            openSession.MarkException("OutOfOrder", timeProvider.GetUtcNow());
        }
        else
        {
            openSession.Complete(entry.OccurredAt, timeProvider.GetUtcNow());
        }

        if (openSession is not null)
        {
            dbContext.AttendanceSessionEvents.Add(AttendanceSessionEvent.FromManual(
                Guid.NewGuid(), openSession.Id, entry.Id, timeProvider.GetUtcNow()));
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task CompleteScanProjectionAsync(
        AttendanceDbContext dbContext,
        AttendanceProjectionWorkItem? workItem,
        CancellationToken cancellationToken)
    {
        workItem?.MarkCompleted(timeProvider.GetUtcNow());
        await dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class SqlAttendanceProjectionReconciler(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    SqlAttendanceDerivationService derivationService,
    TimeProvider timeProvider,
    AttendanceProjectionWorkerOptions? workerOptions = null) : IAttendanceProjectionReconciler
{
    private readonly AttendanceProjectionWorkerOptions options = workerOptions ?? new();

    public async Task<int> ProcessPendingAsync(int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var workItems = await dbContext.AttendanceProjectionWorkItems
            .Where(x => x.Status == AttendanceProjectionWorkStatus.Pending || x.Status == AttendanceProjectionWorkStatus.Failed)
            .Where(x => x.NextAttemptAtUtc <= now && (x.LeaseId == null || x.LeaseExpiresAtUtc <= now))
            .OrderBy(x => x.QueuedAtUtc)
            .Take(limit)
            .ToListAsync(cancellationToken);
        var processed = 0;
        foreach (var workItem in workItems)
        {
            if (!workItem.TryLease(now, options.LeaseDuration, out _))
            {
                continue;
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            var rawScan = await dbContext.RawScanEvents.AsNoTracking().SingleOrDefaultAsync(x => x.Id == workItem.RawScanEventId, cancellationToken);
            if (rawScan is null)
            {
                workItem.MarkFailed("raw_scan_missing", timeProvider.GetUtcNow(), RetryDelay(workItem.AttemptCount));
                await dbContext.SaveChangesAsync(cancellationToken);
                continue;
            }

            try
            {
                await derivationService.DeriveFromScanAsync(rawScan, cancellationToken);
                workItem.MarkCompleted(timeProvider.GetUtcNow());
                processed++;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                workItem.MarkFailed(exception.GetType().Name, timeProvider.GetUtcNow(), RetryDelay(workItem.AttemptCount));
            }

            await dbContext.SaveChangesAsync(cancellationToken);
        }

        return processed;
    }

    private TimeSpan RetryDelay(int attemptCount)
    {
        var exponent = Math.Min(Math.Max(attemptCount - 1, 0), 16);
        var seconds = Math.Min(options.MaximumRetryDelay.TotalSeconds, Math.Pow(2, exponent) * 2);
        return TimeSpan.FromSeconds(Math.Max(0, seconds));
    }
}
