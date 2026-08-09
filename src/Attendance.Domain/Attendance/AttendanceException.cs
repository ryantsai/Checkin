namespace Attendance.Domain.Attendance;

public sealed class AttendanceException
{
    private AttendanceException()
    {
    }

    private AttendanceException(
        Guid id,
        Guid? rawScanEventId,
        Guid? employeeId,
        Guid siteId,
        string code,
        string details,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        RawScanEventId = rawScanEventId;
        EmployeeId = employeeId;
        SiteId = siteId;
        Code = Require(code, nameof(code), 64);
        Details = Require(details, nameof(details), 1000);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public Guid? RawScanEventId { get; private set; }

    public Guid? EmployeeId { get; private set; }

    public Guid SiteId { get; private set; }

    public string Code { get; private set; } = string.Empty;

    public string Details { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public bool IsResolved { get; private set; }

    public static AttendanceException ForScan(
        Guid id,
        Guid rawScanEventId,
        Guid? employeeId,
        Guid siteId,
        string code,
        string details,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || rawScanEventId == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Exception, event, and site identifiers are required.");
        }

        return new AttendanceException(id, rawScanEventId, employeeId, siteId, code, details, createdAtUtc);
    }

    public static AttendanceException ForEmployee(
        Guid id,
        Guid employeeId,
        Guid siteId,
        string code,
        string details,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || employeeId == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Exception, employee, and site identifiers are required.");
        }

        return new AttendanceException(id, null, employeeId, siteId, code, details, createdAtUtc);
    }

    public void Resolve()
    {
        IsResolved = true;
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
