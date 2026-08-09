namespace Attendance.Kiosk.Services;

public enum KioskConnectionState
{
    Starting,
    Discovering,
    Pairing,
    Ready,
    Degraded,
    Disconnected,
    ServiceUnavailable,
    ReaderUnavailable,
    StorageUnavailable,
    UpgradeRequired
}

public enum KioskAttendanceAction
{
    CheckIn,
    CheckOut
}

public enum KioskFeedbackState
{
    Ready,
    Processing,
    Recorded,
    WaitingForNetwork,
    Synchronized,
    Unknown,
    Rejected,
    Conflict,
    Failed
}

public sealed record ReaderStatusSnapshot(
    bool ServiceReachable,
    string ServiceState,
    bool ReaderConnected,
    string ReaderState,
    bool StorageReady,
    string StorageState,
    bool? CentralOnline,
    string CentralState,
    bool RosterReady,
    string RosterState,
    int PendingCount,
    DateTimeOffset? OldestPendingAt,
    string? RosterVersion,
    int ProtocolVersion,
    DateTimeOffset CheckedAtUtc)
{
    public bool CanRecord => ServiceReachable && ReaderConnected && StorageReady;
}

public sealed record KioskEmployee(
    Guid EmployeeId,
    string DisplayName,
    string CardIdentifier,
    bool IsActive,
    string? Department = null)
{
    public string PrivacyName => KioskEmployeeExtensions.PrivacyMaskFor(DisplayName);
}

public sealed record KioskCardEvent(
    Guid EventId,
    string CardIdentifier,
    string? DisplayName,
    DateTimeOffset OccurredAt,
    bool IsStoredLocally,
    bool? IsSynchronized,
    string? ReasonCode = null,
    bool? IsKnownCard = null)
{
    public string PrivacyName => KioskEmployeeExtensions.PrivacyMaskFor(DisplayName);
}

public sealed record KioskRecordResult(
    Guid EventId,
    KioskFeedbackState State,
    string? DisplayName,
    DateTimeOffset OccurredAt,
    bool IsStoredLocally,
    bool IsSynchronized,
    string? ReasonCode = null,
    string? Message = null)
{
    public string PrivacyName => KioskEmployeeExtensions.PrivacyMaskFor(DisplayName);
}

public static class KioskEmployeeExtensions
{
    public static string PrivacyMaskFor(string? displayName)
    {
        var value = displayName?.Trim() ?? string.Empty;
        if (value.Length == 0)
        {
            return "Employee";
        }

        var words = value.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return words.Length == 1
            ? words[0]
            : $"{words[0]} {char.ToUpperInvariant(words[^1][0])}.";
    }
}

public sealed class ReaderServiceException(string message, Exception? innerException = null)
    : Exception(message, innerException);

public interface IReaderServiceClient
{
    bool IsTestMode { get; }

    Task<ReaderStatusSnapshot> GetStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KioskEmployee>> SearchRosterAsync(
        string? search,
        int limit = 20,
        CancellationToken cancellationToken = default);

    Task TriggerRosterSyncAsync(CancellationToken cancellationToken = default);

    Task<KioskRecordResult> RecordManualAttendanceAsync(
        KioskEmployee employee,
        KioskAttendanceAction action,
        CancellationToken cancellationToken = default);

    Task<KioskRecordResult> SimulateCardAsync(CancellationToken cancellationToken = default);

    Task ListenForCardEventsAsync(
        Func<KioskCardEvent, Task> onCardEvent,
        Func<Task>? onReconnected = null,
        CancellationToken cancellationToken = default);
}
