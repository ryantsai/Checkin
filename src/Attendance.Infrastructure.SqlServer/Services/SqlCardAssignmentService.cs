using Attendance.Application.Cards;
using Attendance.Domain.Auditing;
using Attendance.Domain.Cards;
using Attendance.Domain.Roster;
using Attendance.Domain.Sites;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlCardAssignmentService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : ICardAssignmentService
{
    public async Task<CardAssignmentSummary> AssignAsync(
        string cardIdentifier,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var normalizedCard = CardIdentifier.Normalize(cardIdentifier);
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        if (!await dbContext.Employees.AnyAsync(x => x.Id == employeeId && x.IsActive, cancellationToken))
        {
            throw new InvalidOperationException("employee_not_found");
        }

        if (!await dbContext.Sites.AnyAsync(x => x.Id == siteId && x.IsActive, cancellationToken))
        {
            throw new InvalidOperationException("site_not_found");
        }

        var from = effectiveFromUtc.ToUniversalTime();
        var to = effectiveToUtc?.ToUniversalTime();
        var overlap = await dbContext.CardAssignments.AnyAsync(
            x => x.CardIdentifier == normalizedCard &&
                 x.EffectiveFromUtc < (to ?? DateTimeOffset.MaxValue) &&
                 (x.EffectiveToUtc == null || x.EffectiveToUtc > from),
            cancellationToken);
        if (overlap)
        {
            throw new InvalidOperationException("card_assignment_overlap");
        }

        var assignment = CardAssignment.Assign(
            Guid.NewGuid(), normalizedCard, employeeId, siteId, from, actorId, now, to);
        var siteAssignmentExists = await dbContext.EmployeeSiteAssignments.AnyAsync(
            x => x.EmployeeId == employeeId && x.SiteId == siteId &&
                 x.EffectiveFromUtc <= from && (x.EffectiveToUtc == null || x.EffectiveToUtc > from),
            cancellationToken);
        if (!siteAssignmentExists)
        {
            dbContext.EmployeeSiteAssignments.Add(EmployeeSiteAssignment.Create(
                Guid.NewGuid(), employeeId, siteId, from, to));
        }

        dbContext.CardAssignments.Add(assignment);
        var nextSequence = (await dbContext.RosterChanges.MaxAsync(x => (long?)x.Sequence, cancellationToken) ?? 0) + 1;
        dbContext.RosterChanges.Add(RosterChange.Create(nextSequence, siteId, assignment.Id, RosterChangeKind.Upsert, now));
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "card-assignment.created", nameof(CardAssignment), assignment.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(assignment);
    }

    public async Task<IReadOnlyCollection<CardAssignmentSummary>> ListForSiteAsync(
        Guid siteId,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var assignments = await dbContext.CardAssignments.AsNoTracking()
            .Where(x => x.SiteId == siteId)
            .OrderBy(x => x.CardIdentifier)
            .ThenByDescending(x => x.EffectiveFromUtc)
            .ToListAsync(cancellationToken);
        return assignments.Select(ToSummary).ToArray();
    }

    private static CardAssignmentSummary ToSummary(CardAssignment assignment) => new(
        assignment.Id,
        assignment.CardIdentifier,
        assignment.EmployeeId,
        assignment.SiteId,
        assignment.EffectiveFromUtc,
        assignment.EffectiveToUtc);
}
