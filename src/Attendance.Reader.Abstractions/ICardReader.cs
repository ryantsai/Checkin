namespace Attendance.Reader.Abstractions;

public interface ICardReader
{
    string Name { get; }

    IAsyncEnumerable<CardObservation> WatchAsync(CancellationToken cancellationToken);
}

public sealed record CardObservation(
    string CardIdentifier,
    string ReaderName,
    DateTimeOffset ObservedAt);
