namespace Attendance.Domain.Attendance;

public enum AttendanceSessionStatus
{
    Open = 1,
    Completed = 2,
    Exception = 3
}

public sealed class AttendanceSession
{
    private AttendanceSession()
    {
    }

    private AttendanceSession(
        Guid id,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset startUtc,
        Guid policyId,
        int policyVersion,
        DateTimeOffset calculatedAtUtc,
        string source)
    {
        Id = id;
        EmployeeId = employeeId;
        SiteId = siteId;
        StartUtc = startUtc.ToUniversalTime();
        PolicyId = policyId;
        PolicyVersion = policyVersion;
        CalculatedAtUtc = calculatedAtUtc.ToUniversalTime();
        Source = Require(source, nameof(source), 32);
        Status = AttendanceSessionStatus.Open;
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid SiteId { get; private set; }

    public DateTimeOffset StartUtc { get; private set; }

    public DateTimeOffset? EndUtc { get; private set; }

    public AttendanceSessionStatus Status { get; private set; }

    public string? ExceptionCode { get; private set; }

    public Guid PolicyId { get; private set; }

    public int PolicyVersion { get; private set; }

    public DateTimeOffset CalculatedAtUtc { get; private set; }

    public string Source { get; private set; } = string.Empty;

    public static AttendanceSession Open(
        Guid id,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset startUtc,
        Guid policyId,
        int policyVersion,
        DateTimeOffset calculatedAtUtc,
        string source)
    {
        if (id == Guid.Empty || employeeId == Guid.Empty || siteId == Guid.Empty || policyId == Guid.Empty)
        {
            throw new ArgumentException("Session, employee, site, and policy identifiers are required.");
        }

        return new AttendanceSession(id, employeeId, siteId, startUtc, policyId, policyVersion, calculatedAtUtc, source);
    }

    public void Complete(DateTimeOffset endUtc, DateTimeOffset calculatedAtUtc)
    {
        var end = endUtc.ToUniversalTime();
        if (end < StartUtc)
        {
            throw new ArgumentException("Session end must not precede session start.", nameof(endUtc));
        }

        EndUtc = end;
        Status = AttendanceSessionStatus.Completed;
        ExceptionCode = null;
        CalculatedAtUtc = calculatedAtUtc.ToUniversalTime();
    }

    public void MarkException(string exceptionCode, DateTimeOffset calculatedAtUtc)
    {
        if (string.IsNullOrWhiteSpace(exceptionCode))
        {
            throw new ArgumentException("An exception code is required.", nameof(exceptionCode));
        }

        Status = AttendanceSessionStatus.Exception;
        ExceptionCode = exceptionCode.Trim();
        CalculatedAtUtc = calculatedAtUtc.ToUniversalTime();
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
