using Attendance.Application.Attendance;
using Attendance.Domain.Attendance;
using Attendance.Domain.Auditing;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlAttendancePolicyManagementService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : IAttendancePolicyManagementService
{
    public async Task<IReadOnlyCollection<AttendancePolicySummary>> ListAsync(
        Guid siteId,
        bool includeDrafts,
        CancellationToken cancellationToken)
    {
        if (siteId == Guid.Empty)
        {
            throw new ArgumentException("Site identifier is required.", nameof(siteId));
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = dbContext.AttendancePolicies.AsNoTracking().Where(x => x.SiteId == siteId);
        if (!includeDrafts)
        {
            query = query.Where(x => x.IsActive);
        }

        var policies = await query.OrderByDescending(x => x.Version).ToListAsync(cancellationToken);
        return policies.Select(ToSummary).ToArray();
    }

    public async Task<AttendancePolicySummary> CreateAsync(
        Guid siteId,
        AttendancePolicyMode mode,
        TimeSpan duplicateWindow,
        bool activate,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (siteId == Guid.Empty)
        {
            throw new ArgumentException("Site identifier is required.", nameof(siteId));
        }

        if (string.IsNullOrWhiteSpace(actorId))
        {
            throw new ArgumentException("An actor is required.", nameof(actorId));
        }

        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        if (!await dbContext.Sites.AnyAsync(x => x.Id == siteId && x.IsActive, cancellationToken))
        {
            throw new InvalidOperationException("site_not_found");
        }

        var version = (await dbContext.AttendancePolicies
            .Where(x => x.SiteId == siteId)
            .Select(x => (int?)x.Version)
            .MaxAsync(cancellationToken) ?? 0) + 1;
        var policy = activate
            ? AttendancePolicy.Create(Guid.NewGuid(), siteId, version, mode, duplicateWindow, now, actorId.Trim())
            : AttendancePolicy.CreateDraft(Guid.NewGuid(), siteId, version, mode, duplicateWindow, now);

        if (activate)
        {
            var activePolicies = await dbContext.AttendancePolicies
                .Where(x => x.SiteId == siteId && x.IsActive)
                .ToListAsync(cancellationToken);
            foreach (var activePolicy in activePolicies)
            {
                activePolicy.Deactivate();
            }
        }

        dbContext.AttendancePolicies.Add(policy);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId.Trim(), "attendance-policy.created", nameof(AttendancePolicy), policy.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(policy);
    }

    public async Task<AttendancePolicySummary> ActivateAsync(
        Guid policyId,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (policyId == Guid.Empty)
        {
            throw new ArgumentException("Policy identifier is required.", nameof(policyId));
        }

        if (string.IsNullOrWhiteSpace(actorId))
        {
            throw new ArgumentException("An actor is required.", nameof(actorId));
        }

        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var policy = await dbContext.AttendancePolicies.SingleOrDefaultAsync(x => x.Id == policyId, cancellationToken)
            ?? throw new InvalidOperationException("policy_not_found");
        if (policy.IsActive)
        {
            // Activation is idempotent for the already-active immutable version.
            return ToSummary(policy);
        }

        var activePolicies = await dbContext.AttendancePolicies
            .Where(x => x.SiteId == policy.SiteId && x.IsActive)
            .ToListAsync(cancellationToken);
        foreach (var activePolicy in activePolicies)
        {
            activePolicy.Deactivate();
        }

        policy.Activate(actorId.Trim(), now);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId.Trim(), "attendance-policy.activated", nameof(AttendancePolicy), policy.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(policy);
    }

    private static AttendancePolicySummary ToSummary(AttendancePolicy policy) => new(
        policy.Id,
        policy.SiteId,
        policy.Version,
        policy.Mode,
        policy.DuplicateWindow,
        policy.IsActive,
        policy.CreatedAtUtc,
        policy.ActivatedAtUtc,
        policy.ActivatedBy);
}
