namespace Attendance.Contracts.Synchronization;

public sealed record ManualAttendanceEntryRequest(
    Guid ManualEntryId,
    Guid EmployeeId,
    Guid SiteId,
    string Action,
    DateTimeOffset OccurredAt,
    string Reason,
    string Source = "Manual");

public sealed record ManualAttendanceEntryResponse(
    Guid ManualEntryId,
    bool Accepted,
    bool Duplicate,
    string? ReasonCode,
    DateTimeOffset RecordedAtUtc);
