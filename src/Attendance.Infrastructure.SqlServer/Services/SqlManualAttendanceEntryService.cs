using Attendance.Application.Attendance;
using Attendance.Contracts.Synchronization;
using Attendance.Domain.Attendance;
using Attendance.Domain.Auditing;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlManualAttendanceEntryService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider,
    IAttendanceDerivationService? derivationService) : IManualAttendanceEntryService
{
    public async Task<ManualAttendanceEntryResponse> RecordAsync(
        ManualAttendanceEntryRequest request,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        if (request.ManualEntryId == Guid.Empty || request.EmployeeId == Guid.Empty || request.SiteId == Guid.Empty)
        {
            return Rejected(request.ManualEntryId, "invalid_identifier", now);
        }

        if (!string.Equals(request.Source, "Manual", StringComparison.OrdinalIgnoreCase))
        {
            return Rejected(request.ManualEntryId, "invalid_source", now);
        }

        if (!Enum.TryParse<AttendanceAction>(request.Action, true, out var action))
        {
            return Rejected(request.ManualEntryId, "invalid_action", now);
        }

        if (string.IsNullOrWhiteSpace(actorId) || string.IsNullOrWhiteSpace(request.Reason))
        {
            return Rejected(request.ManualEntryId, "reason_and_actor_required", now);
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await dbContext.ManualAttendanceEntries.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == request.ManualEntryId, cancellationToken);
        if (existing is not null)
        {
            var same = existing.EmployeeId == request.EmployeeId &&
                       existing.SiteId == request.SiteId &&
                       existing.Action == action &&
                       existing.OccurredAt == request.OccurredAt.ToUniversalTime() &&
                       existing.Reason == request.Reason.Trim() &&
                       existing.CreatedBy == actorId.Trim();
            return same
                ? new ManualAttendanceEntryResponse(request.ManualEntryId, false, true, null, now)
                : Rejected(request.ManualEntryId, "idempotency_conflict", now);
        }

        var employeeExists = await dbContext.Employees.AnyAsync(x => x.Id == request.EmployeeId && x.IsActive, cancellationToken);
        var siteExists = await dbContext.Sites.AnyAsync(x => x.Id == request.SiteId && x.IsActive, cancellationToken);
        var assigned = await dbContext.EmployeeSiteAssignments.AnyAsync(
            x => x.EmployeeId == request.EmployeeId && x.SiteId == request.SiteId &&
                 x.EffectiveFromUtc <= request.OccurredAt.ToUniversalTime() &&
                 (x.EffectiveToUtc == null || x.EffectiveToUtc > request.OccurredAt.ToUniversalTime()),
            cancellationToken);
        if (!employeeExists || !siteExists || !assigned)
        {
            return Rejected(request.ManualEntryId, "employee_site_not_authorized", now);
        }

        ManualAttendanceEntry entry;
        try
        {
            entry = ManualAttendanceEntry.Create(
                request.ManualEntryId,
                request.EmployeeId,
                request.SiteId,
                action,
                request.OccurredAt,
                request.Reason,
                actorId,
                now);
        }
        catch (ArgumentException)
        {
            return Rejected(request.ManualEntryId, "invalid_entry", now);
        }

        dbContext.ManualAttendanceEntries.Add(entry);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "attendance.manual-entry", nameof(ManualAttendanceEntry), entry.Id, now, entry.Reason));
        await dbContext.SaveChangesAsync(cancellationToken);

        if (derivationService is not null)
        {
            await derivationService.DeriveFromManualAsync(entry.Id, cancellationToken);
        }

        return new ManualAttendanceEntryResponse(entry.Id, true, false, null, now);
    }

    private static ManualAttendanceEntryResponse Rejected(Guid entryId, string reasonCode, DateTimeOffset now) =>
        new(entryId, false, false, reasonCode, now);
}
