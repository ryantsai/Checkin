namespace Attendance.Reader.Worker.Persistence;

public sealed class QueuedScanEvent
{
    public Guid Id { get; set; }
    public Guid SiteId { get; set; }
    public Guid TerminalId { get; set; }
    public long TerminalSequence { get; set; }
    public string CardIdentifier { get; set; } = string.Empty;
    public DateTimeOffset OccurredAt { get; set; }
    public string SyncStatus { get; set; } = "Pending";
    public int AttemptCount { get; set; }
    public DateTimeOffset? LastAttemptAtUtc { get; set; }
    public string? ServerReasonCode { get; set; }
}
