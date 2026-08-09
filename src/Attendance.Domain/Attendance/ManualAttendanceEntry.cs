namespace Attendance.Domain.Attendance;

public enum AttendanceAction
{
    CheckIn = 1,
    CheckOut = 2
}

public enum AttendanceEntrySource
{
    Manual = 1
}

public sealed class ManualAttendanceEntry
{
    private ManualAttendanceEntry()
    {
    }

    private ManualAttendanceEntry(
        Guid id,
        Guid employeeId,
        Guid siteId,
        AttendanceAction action,
        DateTimeOffset occurredAt,
        string reason,
        string createdBy,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        EmployeeId = employeeId;
        SiteId = siteId;
        Action = action;
        OccurredAt = occurredAt.ToUniversalTime();
        Reason = Require(reason, nameof(reason), 1000);
        CreatedBy = Require(createdBy, nameof(createdBy), 256);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        Source = AttendanceEntrySource.Manual;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid SiteId { get; private set; }

    public AttendanceAction Action { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public AttendanceEntrySource Source { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static ManualAttendanceEntry Create(
        Guid id,
        Guid employeeId,
        Guid siteId,
        AttendanceAction action,
        DateTimeOffset occurredAt,
        string reason,
        string createdBy,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || employeeId == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Entry, employee, and site identifiers are required.");
        }

        return new ManualAttendanceEntry(id, employeeId, siteId, action, occurredAt, reason, createdBy, createdAtUtc);
    }

    private static string Require(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A value is required.", parameterName);
        }

        var normalized = value.Trim();
        return normalized.Length > maxLength
            ? throw new ArgumentOutOfRangeException(parameterName, $"Value cannot exceed {maxLength} characters.")
            : normalized;
    }
}
