using Attendance.Reader.Abstractions;

namespace Attendance.Reader.Worker.Scanning;

public sealed class DuplicateObservationPolicy(TimeProvider timeProvider, TimeSpan window)
{
    private readonly object gate = new();
    private readonly Dictionary<string, DateTimeOffset> latest = new(StringComparer.Ordinal);

    public bool IsDuplicate(CardObservation observation)
    {
        if (window <= TimeSpan.Zero)
        {
            return false;
        }

        var key = $"{observation.ReaderName.Trim()}\u001f{observation.NormalizedCardIdentifier}";
        var observedAt = observation.ObservedAt.ToUniversalTime();
        lock (gate)
        {
            if (latest.TryGetValue(key, out var prior) && observedAt - prior <= window && observedAt >= prior - window)
            {
                return true;
            }
            return false;
        }
    }

    /// <summary>Records an observation only after its SQLite transaction has committed.</summary>
    public void Record(CardObservation observation)
    {
        if (window <= TimeSpan.Zero)
        {
            return;
        }

        var key = $"{observation.ReaderName.Trim()}\u001f{observation.NormalizedCardIdentifier}";
        lock (gate)
        {
            latest[key] = observation.ObservedAt.ToUniversalTime();
            if (latest.Count > 2048)
            {
                var cutoff = timeProvider.GetUtcNow() - window - window;
                foreach (var stale in latest.Where(pair => pair.Value < cutoff).Select(pair => pair.Key).ToArray())
                {
                    latest.Remove(stale);
                }
            }
        }
    }
}
