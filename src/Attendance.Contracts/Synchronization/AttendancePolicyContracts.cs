namespace Attendance.Contracts.Synchronization;

public sealed record AttendancePolicyCreateRequest(
    string Mode = "AutomaticToggle",
    int DuplicateWindowSeconds = 30,
    bool Activate = true);

public sealed record AttendancePolicyResponse(
    Guid Id,
    Guid SiteId,
    int Version,
    string Mode,
    int DuplicateWindowSeconds,
    bool IsActive,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? ActivatedAtUtc,
    string? ActivatedBy);

public sealed record AttendanceProjectionRebuildRequest(
    Guid? EmployeeId = null,
    Guid? SiteId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    Guid? ProjectionKey = null);
