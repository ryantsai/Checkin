namespace Attendance.Contracts.Synchronization;

public sealed record SyncScanEventsRequest(
    int SchemaVersion,
    Guid TerminalId,
    IReadOnlyCollection<ScanEventDto> Events);

public sealed record ScanEventDto(
    Guid EventId,
    Guid SiteId,
    Guid TerminalId,
    long TerminalSequence,
    string CardIdentifier,
    string EventType,
    DateTimeOffset OccurredAt,
    short DeviceUtcOffsetMinutes);
