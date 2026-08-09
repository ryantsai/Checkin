namespace Attendance.Domain.Attendance;

public sealed class AttendanceSessionEvent
{
    private AttendanceSessionEvent()
    {
    }

    private AttendanceSessionEvent(Guid id, Guid sessionId, Guid? rawScanEventId, Guid? manualEntryId, DateTimeOffset createdAtUtc)
    {
        Id = id;
        SessionId = sessionId;
        RawScanEventId = rawScanEventId;
        ManualEntryId = manualEntryId;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public Guid SessionId { get; private set; }

    public Guid? RawScanEventId { get; private set; }

    public Guid? ManualEntryId { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static AttendanceSessionEvent FromRaw(Guid id, Guid sessionId, Guid rawScanEventId, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || sessionId == Guid.Empty || rawScanEventId == Guid.Empty)
        {
            throw new ArgumentException("Event identifiers are required.");
        }

        return new AttendanceSessionEvent(id, sessionId, rawScanEventId, null, createdAtUtc);
    }

    public static AttendanceSessionEvent FromManual(Guid id, Guid sessionId, Guid manualEntryId, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || sessionId == Guid.Empty || manualEntryId == Guid.Empty)
        {
            throw new ArgumentException("Event identifiers are required.");
        }

        return new AttendanceSessionEvent(id, sessionId, null, manualEntryId, createdAtUtc);
    }
}
