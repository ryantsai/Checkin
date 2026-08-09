using System.Globalization;
using Attendance.Application.Roster;
using Attendance.Contracts.Synchronization;
using Attendance.Domain.Roster;
using Attendance.Domain.Terminals;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlRosterSyncService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : IRosterSyncService
{
    public async Task<RosterSyncResponse> GetAsync(
        Guid terminalId,
        string? cursor,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var terminal = await dbContext.Terminals.AsNoTracking().SingleOrDefaultAsync(x => x.Id == terminalId, cancellationToken)
            ?? throw new InvalidOperationException("terminal_not_found");
        if (!terminal.IsActive || terminal.CredentialState != TerminalCredentialState.Active)
        {
            throw new InvalidOperationException("terminal_revoked");
        }

        var generatedAt = timeProvider.GetUtcNow();
        var latestSequence = await dbContext.RosterChanges
            .Where(x => x.SiteId == terminal.SiteId)
            .Select(x => (long?)x.Sequence)
            .MaxAsync(cancellationToken) ?? 0;
        var parsedCursor = TryParseCursor(cursor);
        var fullSnapshot = parsedCursor is null;
        var assignments = new List<RosterAssignmentDto>();
        var tombstones = new List<RosterTombstoneDto>();

        if (fullSnapshot)
        {
            var activeAssignments = await dbContext.CardAssignments.AsNoTracking()
                .Join(dbContext.Employees.AsNoTracking(), assignment => assignment.EmployeeId, employee => employee.Id, (assignment, employee) => new { assignment, employee })
                .Where(x => x.assignment.SiteId == terminal.SiteId && x.employee.IsActive &&
                            x.assignment.EffectiveFromUtc <= generatedAt &&
                            (x.assignment.EffectiveToUtc == null || x.assignment.EffectiveToUtc > generatedAt))
                .OrderBy(x => x.assignment.CardIdentifier)
                .ToListAsync(cancellationToken);
            assignments.AddRange(activeAssignments.Select(x => ToAssignment(x.assignment, x.employee.DisplayName)));
        }
        else
        {
            var changes = await dbContext.RosterChanges.AsNoTracking()
                .Where(x => x.SiteId == terminal.SiteId && x.Sequence > parsedCursor!.Value)
                .OrderBy(x => x.Sequence)
                .ToListAsync(cancellationToken);
            var assignmentIds = changes.Where(x => x.Kind == RosterChangeKind.Upsert).Select(x => x.AssignmentId).ToArray();
            var changedAssignments = await dbContext.CardAssignments.AsNoTracking()
                .Join(dbContext.Employees.AsNoTracking(), assignment => assignment.EmployeeId, employee => employee.Id, (assignment, employee) => new { assignment, employee })
                .Where(x => assignmentIds.Contains(x.assignment.Id))
                .ToDictionaryAsync(x => x.assignment.Id, cancellationToken);
            foreach (var change in changes)
            {
                if (change.Kind == RosterChangeKind.Tombstone || !changedAssignments.TryGetValue(change.AssignmentId, out var changed))
                {
                    var old = await dbContext.CardAssignments.AsNoTracking().SingleOrDefaultAsync(x => x.Id == change.AssignmentId, cancellationToken);
                    if (old is not null)
                    {
                        tombstones.Add(new RosterTombstoneDto(old.Id, old.CardIdentifier, change.ChangedAtUtc));
                    }
                }
                else if (changed.employee.IsActive && (changed.assignment.EffectiveToUtc is null || changed.assignment.EffectiveToUtc > generatedAt))
                {
                    assignments.Add(ToAssignment(changed.assignment, changed.employee.DisplayName));
                }
                else
                {
                    tombstones.Add(new RosterTombstoneDto(changed.assignment.Id, changed.assignment.CardIdentifier, change.ChangedAtUtc));
                }
            }
        }

        var nextCursor = latestSequence.ToString(CultureInfo.InvariantCulture);
        return new RosterSyncResponse(
            1,
            terminal.Id,
            terminal.SiteId,
            nextCursor,
            fullSnapshot,
            generatedAt,
            assignments,
            tombstones,
            generatedAt.AddHours(24));
    }

    private static long? TryParseCursor(string? cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        return long.TryParse(cursor, NumberStyles.None, CultureInfo.InvariantCulture, out var result) && result >= 0
            ? result
            : null;
    }

    private static RosterAssignmentDto ToAssignment(
        Attendance.Domain.Cards.CardAssignment assignment,
        string displayName) => new(
        assignment.Id,
        assignment.EmployeeId,
        assignment.CardIdentifier,
        displayName,
        true,
        assignment.EffectiveFromUtc,
        assignment.EffectiveToUtc);
}
