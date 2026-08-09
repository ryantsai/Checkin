namespace Attendance.Server.Features.Admin;

public sealed record AdminDashboardSnapshot(
    int ActiveSites,
    int ActiveTerminals,
    int OnlineTerminals,
    int DegradedTerminals,
    int OfflineTerminals,
    int PendingEvents,
    DateTimeOffset? OldestPendingEventUtc,
    int OpenSessions,
    int UnresolvedExceptions,
    IReadOnlyCollection<AdminActivityRow> RecentActivity);

public sealed record AdminActivityRow(
    Guid Id,
    string Action,
    string EntityType,
    DateTimeOffset CreatedAtUtc,
    string ActorLabel);

public sealed record AdminTerminalRow(
    Guid Id,
    Guid SiteId,
    string SiteName,
    string Name,
    bool IsActive,
    bool CredentialActive,
    long LastAcceptedSequence,
    DateTimeOffset? LastSeenAtUtc,
    TerminalPresence Presence);

public enum TerminalPresence
{
    NeverSeen,
    Online,
    Degraded,
    Offline
}

public sealed record AttendanceSessionRow(
    Guid Id,
    Guid EmployeeId,
    string EmployeeLabel,
    Guid SiteId,
    string SiteName,
    DateTimeOffset StartUtc,
    DateTimeOffset? EndUtc,
    string Status,
    string Source,
    string? ExceptionCode);

public sealed record AttendanceExceptionRow(
    Guid Id,
    Guid? EmployeeId,
    string EmployeeLabel,
    Guid SiteId,
    string SiteName,
    string Code,
    string Details,
    DateTimeOffset CreatedAtUtc,
    bool IsResolved);

public sealed record AdminAuditRow(
    Guid Id,
    string ActorId,
    string Action,
    string EntityType,
    Guid EntityId,
    string? Reason,
    DateTimeOffset CreatedAtUtc);

public sealed record UserAdminSummary(
    string Id,
    string? Email,
    string? UserName,
    bool IsActive,
    Guid? EmployeeId,
    string? EmployeeLabel,
    IReadOnlyCollection<string> Roles);

public sealed record UserAdminCreateRequest(
    string Email,
    string? UserName,
    Guid? EmployeeId);

public sealed record UserAdminResult(
    bool Succeeded,
    string? ErrorCode,
    UserAdminSummary? User,
    bool RequiresPasswordSetup = true);

public sealed record AdminEmployeeCardRow(
    Guid Id,
    string CardIdentifier,
    Guid EmployeeId,
    string EmployeeLabel,
    Guid SiteId,
    string SiteName,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc);

public interface IAdminQueryService
{
    Task<AdminDashboardSnapshot> GetDashboardAsync(CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AdminTerminalRow>> ListTerminalsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AttendanceSessionRow>> ListSessionsAsync(
        Guid? siteId,
        Guid? employeeId,
        int limit,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AttendanceExceptionRow>> ListExceptionsAsync(
        Guid? siteId,
        bool unresolvedOnly,
        int limit,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AdminAuditRow>> ListAuditAsync(int limit, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AdminEmployeeCardRow>> ListCardAssignmentsAsync(
        Guid siteId,
        CancellationToken cancellationToken);
}

public interface IUserAdministration
{
    Task<IReadOnlyCollection<UserAdminSummary>> ListUsersAsync(CancellationToken cancellationToken);

    Task<UserAdminResult> CreateUserAsync(
        UserAdminCreateRequest request,
        string actorId,
        CancellationToken cancellationToken);

    Task<UserAdminResult> SetActiveAsync(
        string userId,
        bool active,
        string actorId,
        CancellationToken cancellationToken);

    Task<UserAdminResult> LinkEmployeeAsync(
        string userId,
        Guid? employeeId,
        string actorId,
        CancellationToken cancellationToken);

    Task<UserAdminResult> AssignRolesAsync(
        string userId,
        IReadOnlyCollection<string> roles,
        string actorId,
        CancellationToken cancellationToken);
}

public interface IRoleAdministration
{
    Task<IReadOnlyCollection<string>> ListRolesAsync(CancellationToken cancellationToken);
}
