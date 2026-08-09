namespace Attendance.Domain.Roster;

public enum RosterChangeKind
{
    Upsert = 1,
    Tombstone = 2
}

public sealed class RosterChange
{
    private RosterChange()
    {
    }

    private RosterChange(
        long sequence,
        Guid siteId,
        Guid assignmentId,
        RosterChangeKind kind,
        DateTimeOffset changedAtUtc)
    {
        Sequence = sequence;
        SiteId = siteId;
        AssignmentId = assignmentId;
        Kind = kind;
        ChangedAtUtc = changedAtUtc.ToUniversalTime();
    }

    public long Sequence { get; private set; }

    public Guid SiteId { get; private set; }

    public Guid AssignmentId { get; private set; }

    public RosterChangeKind Kind { get; private set; }

    public DateTimeOffset ChangedAtUtc { get; private set; }

    public static RosterChange Create(
        long sequence,
        Guid siteId,
        Guid assignmentId,
        RosterChangeKind kind,
        DateTimeOffset changedAtUtc)
    {
        if (sequence <= 0 || siteId == Guid.Empty || assignmentId == Guid.Empty)
        {
            throw new ArgumentException("Sequence and roster identifiers are required.");
        }

        return new RosterChange(sequence, siteId, assignmentId, kind, changedAtUtc);
    }
}
