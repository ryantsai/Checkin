namespace Attendance.Contracts.Synchronization;

public sealed record SyncScanEventsResponse(
    int SchemaVersion,
    IReadOnlyCollection<ScanEventSyncResult> Results,
    string? NextRosterCursor);

public sealed record ScanEventSyncResult(
    Guid EventId,
    ScanEventSyncOutcome Outcome,
    string? ReasonCode);

public enum ScanEventSyncOutcome
{
    Accepted = 1,
    Duplicate = 2,
    Rejected = 3,
    Conflict = 4
}
