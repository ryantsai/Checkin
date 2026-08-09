namespace Attendance.Contracts.Synchronization;

public sealed record RosterSyncResponse(
    int SchemaVersion,
    Guid TerminalId,
    Guid SiteId,
    string Cursor,
    bool FullSnapshot,
    DateTimeOffset GeneratedAtUtc,
    IReadOnlyCollection<RosterAssignmentDto> Assignments,
    IReadOnlyCollection<RosterTombstoneDto> Tombstones,
    DateTimeOffset? ExpiresAtUtc = null);

public sealed record RosterAssignmentDto(
    Guid AssignmentId,
    Guid EmployeeId,
    string CardIdentifier,
    string DisplayName,
    bool IsActive,
    DateTimeOffset EffectiveFromUtc,
    DateTimeOffset? EffectiveToUtc);

public sealed record RosterTombstoneDto(Guid AssignmentId, string CardIdentifier, DateTimeOffset RemovedAtUtc);
