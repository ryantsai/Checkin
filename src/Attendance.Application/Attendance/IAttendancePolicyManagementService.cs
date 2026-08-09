using Attendance.Domain.Attendance;

namespace Attendance.Application.Attendance;

public sealed record AttendancePolicySummary(
    Guid Id,
    Guid SiteId,
    int Version,
    AttendancePolicyMode Mode,
    TimeSpan DuplicateWindow,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ActivatedAtUtc,
    string? ActivatedBy);

public interface IAttendancePolicyManagementService
{
    Task<IReadOnlyCollection<AttendancePolicySummary>> ListAsync(
        Guid siteId,
        bool includeDrafts,
        CancellationToken cancellationToken);

    Task<AttendancePolicySummary> CreateAsync(
        Guid siteId,
        AttendancePolicyMode mode,
        TimeSpan duplicateWindow,
        bool activate,
        string actorId,
        CancellationToken cancellationToken);

    Task<AttendancePolicySummary> ActivateAsync(
        Guid policyId,
        string actorId,
        CancellationToken cancellationToken);
}
