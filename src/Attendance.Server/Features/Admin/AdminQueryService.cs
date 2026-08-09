using Attendance.Domain.Attendance;
using Attendance.Domain.Terminals;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Server.Features.Admin;

public sealed class AdminQueryService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : IAdminQueryService
{
    public async Task<AdminDashboardSnapshot> GetDashboardAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);

        var activeSites = await db.Sites.AsNoTracking().CountAsync(x => x.IsActive, cancellationToken);
        var terminals = await db.Terminals.AsNoTracking()
            .Where(x => x.IsActive)
            .Select(x => new TerminalHealthProjection(x.LastSeenAtUtc, x.CredentialState))
            .ToListAsync(cancellationToken);
        var pending = await db.AttendanceProjectionWorkItems.AsNoTracking()
            .Where(x => x.Status == AttendanceProjectionWorkStatus.Pending || x.Status == AttendanceProjectionWorkStatus.Failed)
            .Select(x => x.QueuedAtUtc)
            .ToListAsync(cancellationToken);
        var openSessions = await db.AttendanceSessions.AsNoTracking()
            .CountAsync(x => x.Status == AttendanceSessionStatus.Open, cancellationToken);
        var unresolvedExceptions = await db.AttendanceExceptions.AsNoTracking()
            .CountAsync(x => !x.IsResolved, cancellationToken);
        var recent = await db.AuditEntries.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(8)
            .Select(x => new AdminActivityRow(x.Id, x.Action, x.EntityType, x.CreatedAtUtc, x.ActorId))
            .ToListAsync(cancellationToken);

        var online = terminals.Count(x => GetPresence(x.LastSeenAtUtc, now) == TerminalPresence.Online);
        var degraded = terminals.Count(x => GetPresence(x.LastSeenAtUtc, now) == TerminalPresence.Degraded);
        var offline = terminals.Count(x => GetPresence(x.LastSeenAtUtc, now) is TerminalPresence.Offline or TerminalPresence.NeverSeen);

        return new AdminDashboardSnapshot(
            activeSites,
            terminals.Count,
            online,
            degraded,
            offline,
            pending.Count,
            pending.Count == 0 ? null : pending.Min(),
            openSessions,
            unresolvedExceptions,
            recent);
    }

    public async Task<IReadOnlyCollection<AdminTerminalRow>> ListTerminalsAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var terminals = await (
            from terminal in db.Terminals.AsNoTracking()
            join site in db.Sites.AsNoTracking() on terminal.SiteId equals site.Id
            orderby site.Name, terminal.Name
            select new AdminTerminalRowProjection(
                terminal.Id,
                terminal.SiteId,
                site.Name,
                terminal.Name,
                terminal.IsActive,
                terminal.CredentialState,
                terminal.LastAcceptedSequence,
                terminal.LastSeenAtUtc))
            .ToListAsync(cancellationToken);

        return terminals.Select(x => new AdminTerminalRow(
            x.Id,
            x.SiteId,
            x.SiteName,
            x.Name,
            x.IsActive,
            x.CredentialState == TerminalCredentialState.Active,
            x.LastAcceptedSequence,
            x.LastSeenAtUtc,
            GetPresence(x.LastSeenAtUtc, now))).ToArray();
    }

    public async Task<IReadOnlyCollection<AttendanceSessionRow>> ListSessionsAsync(
        Guid? siteId,
        Guid? employeeId,
        int limit,
        CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.AttendanceSessions.AsNoTracking().AsQueryable();
        if (siteId.HasValue)
        {
            query = query.Where(x => x.SiteId == siteId.Value);
        }

        if (employeeId.HasValue)
        {
            query = query.Where(x => x.EmployeeId == employeeId.Value);
        }

        var sessions = await query.OrderByDescending(x => x.StartUtc).Take(limit).ToListAsync(cancellationToken);
        var employeeIds = sessions.Select(x => x.EmployeeId).Distinct().ToArray();
        var siteIds = sessions.Select(x => x.SiteId).Distinct().ToArray();
        var employeeLabels = await db.Employees.AsNoTracking()
            .Where(x => employeeIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => $"{x.EmployeeNumber} · {x.DisplayName}", cancellationToken);
        var siteLabels = await db.Sites.AsNoTracking()
            .Where(x => siteIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

        return sessions.Select(x => new AttendanceSessionRow(
            x.Id,
            x.EmployeeId,
            employeeLabels.GetValueOrDefault(x.EmployeeId, "Unknown employee"),
            x.SiteId,
            siteLabels.GetValueOrDefault(x.SiteId, "Unknown site"),
            x.StartUtc,
            x.EndUtc,
            x.Status.ToString(),
            x.Source,
            x.ExceptionCode)).ToArray();
    }

    public async Task<IReadOnlyCollection<AttendanceExceptionRow>> ListExceptionsAsync(
        Guid? siteId,
        bool unresolvedOnly,
        int limit,
        CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var query = db.AttendanceExceptions.AsNoTracking().AsQueryable();
        if (siteId.HasValue)
        {
            query = query.Where(x => x.SiteId == siteId.Value);
        }

        if (unresolvedOnly)
        {
            query = query.Where(x => !x.IsResolved);
        }

        var exceptions = await query.OrderByDescending(x => x.CreatedAtUtc).Take(limit).ToListAsync(cancellationToken);
        var employeeIds = exceptions.Where(x => x.EmployeeId.HasValue).Select(x => x.EmployeeId!.Value).Distinct().ToArray();
        var siteIds = exceptions.Select(x => x.SiteId).Distinct().ToArray();
        var employeeLabels = await db.Employees.AsNoTracking()
            .Where(x => employeeIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => $"{x.EmployeeNumber} · {x.DisplayName}", cancellationToken);
        var siteLabels = await db.Sites.AsNoTracking()
            .Where(x => siteIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken);

        return exceptions.Select(x => new AttendanceExceptionRow(
            x.Id,
            x.EmployeeId,
            x.EmployeeId.HasValue ? employeeLabels.GetValueOrDefault(x.EmployeeId.Value, "Unknown employee") : "Unassigned",
            x.SiteId,
            siteLabels.GetValueOrDefault(x.SiteId, "Unknown site"),
            x.Code,
            x.Details,
            x.CreatedAtUtc,
            x.IsResolved)).ToArray();
    }

    public async Task<IReadOnlyCollection<AdminAuditRow>> ListAuditAsync(int limit, CancellationToken cancellationToken)
    {
        limit = Math.Clamp(limit, 1, 500);
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await db.AuditEntries.AsNoTracking()
            .OrderByDescending(x => x.CreatedAtUtc)
            .Take(limit)
            .Select(x => new AdminAuditRow(x.Id, x.ActorId, x.Action, x.EntityType, x.EntityId, x.Reason, x.CreatedAtUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyCollection<AdminEmployeeCardRow>> ListCardAssignmentsAsync(
        Guid siteId,
        CancellationToken cancellationToken)
    {
        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var assignments = await db.CardAssignments.AsNoTracking()
            .Where(x => x.SiteId == siteId)
            .OrderByDescending(x => x.EffectiveFromUtc)
            .ToListAsync(cancellationToken);
        var employeeIds = assignments.Select(x => x.EmployeeId).Distinct().ToArray();
        var employees = await db.Employees.AsNoTracking()
            .Where(x => employeeIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => $"{x.EmployeeNumber} · {x.DisplayName}", cancellationToken);
        var siteName = await db.Sites.AsNoTracking()
            .Where(x => x.Id == siteId)
            .Select(x => x.Name)
            .SingleOrDefaultAsync(cancellationToken) ?? "Unknown site";

        return assignments.Select(x => new AdminEmployeeCardRow(
            x.Id,
            MaskCard(x.CardIdentifier),
            x.EmployeeId,
            employees.GetValueOrDefault(x.EmployeeId, "Unknown employee"),
            x.SiteId,
            siteName,
            x.EffectiveFromUtc,
            x.EffectiveToUtc)).ToArray();
    }

    public static TerminalPresence GetPresence(DateTimeOffset? lastSeenAtUtc, DateTimeOffset now)
    {
        if (!lastSeenAtUtc.HasValue)
        {
            return TerminalPresence.NeverSeen;
        }

        var age = now - lastSeenAtUtc.Value.ToUniversalTime();
        return age <= TimeSpan.FromMinutes(5)
            ? TerminalPresence.Online
            : age <= TimeSpan.FromMinutes(30)
                ? TerminalPresence.Degraded
                : TerminalPresence.Offline;
    }

    private static string MaskCard(string cardIdentifier)
    {
        var normalized = cardIdentifier.Trim();
        return normalized.Length <= 4 ? "••••" : $"••••{normalized[^4..]}";
    }

    private sealed record TerminalHealthProjection(
        DateTimeOffset? LastSeenAtUtc,
        TerminalCredentialState CredentialState);

    private sealed record AdminTerminalRowProjection(
        Guid Id,
        Guid SiteId,
        string SiteName,
        string Name,
        bool IsActive,
        TerminalCredentialState CredentialState,
        long LastAcceptedSequence,
        DateTimeOffset? LastSeenAtUtc);
}
