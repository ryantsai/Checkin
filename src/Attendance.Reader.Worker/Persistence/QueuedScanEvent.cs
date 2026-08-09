namespace Attendance.Reader.Worker.Persistence;

public sealed class QueuedScanEvent
{
    public Guid Id { get; set; }
    public Guid SiteId { get; set; }
    public Guid TerminalId { get; set; }
    public long TerminalSequence { get; set; }
    public string CardIdentifier { get; set; } = string.Empty;
    public string EventType { get; set; } = "CardPresented";
    public DateTimeOffset OccurredAt { get; set; }
    public short DeviceUtcOffsetMinutes { get; set; }
    public string ReaderName { get; set; } = string.Empty;
    public string CardTechnology { get; set; } = "Unknown";
    public QueuedScanStatus SyncStatus { get; set; } = QueuedScanStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset? LastAttemptAtUtc { get; set; }
    public DateTimeOffset? NextAttemptAtUtc { get; set; }
    public Guid? LeaseId { get; set; }
    public DateTimeOffset? LeaseExpiresAtUtc { get; set; }
    public string? ServerReasonCode { get; set; }
}

public enum QueuedScanStatus
{
    Pending = 1,
    InFlight = 2,
    Accepted = 3,
    Duplicate = 4,
    Rejected = 5,
    Conflict = 6
}
