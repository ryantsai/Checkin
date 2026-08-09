using Attendance.Application.Sites;
using Attendance.Domain.Attendance;
using Attendance.Domain.Auditing;
using Attendance.Domain.Sites;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlSiteManagementService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : ISiteManagementService
{
    public async Task<SiteSummary> CreateSiteAsync(
        string name,
        string timeZoneId,
        string actorId,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var normalizedName = name?.Trim() ?? string.Empty;
        if (await dbContext.Sites.AnyAsync(x => x.Name == normalizedName, cancellationToken))
        {
            throw new InvalidOperationException("site_name_exists");
        }

        var site = Site.Create(Guid.NewGuid(), normalizedName, timeZoneId, now);
        var policy = AttendancePolicy.Create(
            Guid.NewGuid(), site.Id, 1, AttendancePolicyMode.AutomaticToggle, TimeSpan.FromSeconds(30), now, actorId);
        dbContext.Sites.Add(site);
        dbContext.AttendancePolicies.Add(policy);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId, "site.created", nameof(Site), site.Id, now));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(site);
    }

    public async Task<IReadOnlyCollection<SiteSummary>> ListSitesAsync(
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = dbContext.Sites.AsNoTracking().AsQueryable();
        if (!includeInactive)
        {
            query = query.Where(x => x.IsActive);
        }

        var sites = await query.OrderBy(x => x.Name).ToListAsync(cancellationToken);
        return sites.Select(ToSummary).ToArray();
    }

    private static SiteSummary ToSummary(Site site) => new(site.Id, site.Name, site.TimeZoneId, site.IsActive);
}
