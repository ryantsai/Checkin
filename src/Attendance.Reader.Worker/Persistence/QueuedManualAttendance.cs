namespace Attendance.Reader.Worker.Persistence;

public sealed class QueuedManualAttendance
{
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid SiteId { get; set; }
    public string Action { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Source { get; set; } = "Manual";
    public ManualAttendanceSyncStatus SyncStatus { get; set; } = ManualAttendanceSyncStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset? LastAttemptAtUtc { get; set; }
    public DateTimeOffset? NextAttemptAtUtc { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; set; }
    public string? ServerReasonCode { get; set; }
    public Guid? CentralRecordId { get; set; }
}

public enum ManualAttendanceSyncStatus
{
    Pending = 1,
    InFlight = 2,
    Accepted = 3,
    Duplicate = 4,
    Rejected = 5,
    Conflict = 6
}
