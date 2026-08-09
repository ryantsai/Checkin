namespace Attendance.Reader.Worker.Synchronization;

public sealed class ReaderSyncHealth
{
    private readonly TimeProvider clock;
    private readonly object gate = new();
    private string centralState = "unknown";
    private DateTimeOffset? lastSuccessfulSyncUtc;
    private string rosterState = "unknown";
    private DateTimeOffset? lastRosterRefreshUtc;

    public ReaderSyncHealth(TimeProvider? timeProvider = null) => clock = timeProvider ?? TimeProvider.System;

    public (string State, DateTimeOffset? LastSuccessUtc) Central
    {
        get { lock (gate) return (centralState, lastSuccessfulSyncUtc); }
    }

    public (string State, DateTimeOffset? LastRefreshUtc) Roster
    {
        get { lock (gate) return (rosterState, lastRosterRefreshUtc); }
    }

    public void ReportCentral(bool succeeded)
    {
        lock (gate)
        {
            centralState = succeeded ? "reachable" : "degraded";
            if (succeeded)
            {
                lastSuccessfulSyncUtc = clock.GetUtcNow();
            }
        }
    }

    public void ReportRoster(bool succeeded)
    {
        lock (gate)
        {
            rosterState = succeeded ? "current" : "degraded";
            if (succeeded)
            {
                lastRosterRefreshUtc = clock.GetUtcNow();
            }
        }
    }
}
