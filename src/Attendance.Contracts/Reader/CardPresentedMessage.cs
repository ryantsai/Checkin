namespace Attendance.Contracts.Reader;

public sealed record CardPresentedMessage(
    int SchemaVersion,
    Guid EventId,
    Guid TerminalId,
    string CardIdentifier,
    DateTimeOffset OccurredAt,
    bool IsStoredLocally,
    string ConnectivityStatus);
