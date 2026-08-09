namespace Attendance.Domain.Sites;

public sealed class EmployeeSiteAssignment
{
    private EmployeeSiteAssignment()
    {
    }

    private EmployeeSiteAssignment(
        Guid id,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc)
    {
        Id = id;
        EmployeeId = employeeId;
        SiteId = siteId;
        EffectiveFromUtc = effectiveFromUtc.ToUniversalTime();
        EffectiveToUtc = effectiveToUtc?.ToUniversalTime();
        ValidateRange(EffectiveFromUtc, EffectiveToUtc);
    }

    public Guid Id { get; private set; }

    public Guid EmployeeId { get; private set; }

    public Guid SiteId { get; private set; }

    public DateTimeOffset EffectiveFromUtc { get; private set; }

    public DateTimeOffset? EffectiveToUtc { get; private set; }

    public static EmployeeSiteAssignment Create(
        Guid id,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc = null)
    {
        if (id == Guid.Empty || employeeId == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Assignment, employee, and site identifiers are required.");
        }

        return new EmployeeSiteAssignment(id, employeeId, siteId, effectiveFromUtc, effectiveToUtc);
    }

    public bool IsEffectiveAt(DateTimeOffset instantUtc)
    {
        var instant = instantUtc.ToUniversalTime();
        return EffectiveFromUtc <= instant && (EffectiveToUtc is null || instant < EffectiveToUtc.Value);
    }

    public void EndAt(DateTimeOffset effectiveToUtc)
    {
        var end = effectiveToUtc.ToUniversalTime();
        ValidateRange(EffectiveFromUtc, end);
        EffectiveToUtc = end;
    }

    private static void ValidateRange(DateTimeOffset from, DateTimeOffset? to)
    {
        if (to is not null && to <= from)
        {
            throw new ArgumentException("Effective end must be after effective start.");
        }
    }
}
