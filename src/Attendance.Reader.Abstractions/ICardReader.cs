namespace Attendance.Reader.Abstractions;

public interface ICardReader
{
    string Name { get; }

    ReaderConnectionState ConnectionState { get; }

    IAsyncEnumerable<CardObservation> WatchAsync(CancellationToken cancellationToken);
}

public sealed record CardObservation(
    string CardIdentifier,
    string ReaderName,
    DateTimeOffset ObservedAt,
    CardTechnology Technology = CardTechnology.Unknown,
    string? ReaderInstanceId = null)
{
    public string NormalizedCardIdentifier => CardIdentifier.Trim().ToUpperInvariant();
}

public enum CardTechnology
{
    Unknown = 0,
    Contactless = 1,
    Contact = 2,
    MagneticStripe = 3
}

public enum ReaderConnectionState
{
    Unknown = 0,
    Disconnected = 1,
    Connecting = 2,
    Connected = 3,
    Faulted = 4
}

public sealed record ReaderStatus(
    string Name,
    ReaderConnectionState State,
    DateTimeOffset ChangedAt,
    string? DiagnosticCode = null);
