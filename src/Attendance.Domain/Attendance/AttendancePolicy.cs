namespace Attendance.Domain.Attendance;

public enum AttendancePolicyMode
{
    AutomaticToggle = 1,
    ExplicitActions = 2
}

public sealed class AttendancePolicy
{
    private AttendancePolicy()
    {
    }

    private AttendancePolicy(
        Guid id,
        Guid siteId,
        int version,
        AttendancePolicyMode mode,
        TimeSpan duplicateWindow,
        DateTimeOffset createdAtUtc,
        bool isActive,
        string? activatedBy = null)
    {
        Id = id;
        SiteId = siteId;
        Version = version;
        Mode = mode;
        DuplicateWindow = duplicateWindow;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        IsActive = isActive;
        ActivatedAtUtc = isActive ? CreatedAtUtc : null;
        ActivatedBy = isActive && !string.IsNullOrWhiteSpace(activatedBy) ? activatedBy.Trim() : null;
    }

    public Guid Id { get; private set; }

    public Guid SiteId { get; private set; }

    public int Version { get; private set; }

    public AttendancePolicyMode Mode { get; private set; }

    public TimeSpan DuplicateWindow { get; private set; }

    public bool IsActive { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    /// <summary>
    /// The first UTC instant at which this immutable version was activated.
    /// A null value identifies a draft policy.
    /// </summary>
    public DateTimeOffset? ActivatedAtUtc { get; private set; }

    /// <summary>
    /// The administrator or service principal that activated this version.
    /// </summary>
    public string? ActivatedBy { get; private set; }

    public static AttendancePolicy Create(
        Guid id,
        Guid siteId,
        int version,
        AttendancePolicyMode mode,
        TimeSpan duplicateWindow,
        DateTimeOffset createdAtUtc,
        string? activatedBy = null)
    {
        if (id == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Policy and site identifiers are required.");
        }

        if (version <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version));
        }

        if (duplicateWindow < TimeSpan.Zero || duplicateWindow > TimeSpan.FromHours(1))
        {
            throw new ArgumentOutOfRangeException(nameof(duplicateWindow));
        }

        return new AttendancePolicy(id, siteId, version, mode, duplicateWindow, createdAtUtc, isActive: true, activatedBy: activatedBy);
    }

    public static AttendancePolicy CreateDraft(
        Guid id,
        Guid siteId,
        int version,
        AttendancePolicyMode mode,
        TimeSpan duplicateWindow,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Policy and site identifiers are required.");
        }

        if (version <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(version));
        }

        if (duplicateWindow < TimeSpan.Zero || duplicateWindow > TimeSpan.FromHours(1))
        {
            throw new ArgumentOutOfRangeException(nameof(duplicateWindow));
        }

        return new AttendancePolicy(id, siteId, version, mode, duplicateWindow, createdAtUtc, isActive: false);
    }

    public void Activate(string activatedBy, DateTimeOffset activatedAtUtc)
    {
        if (IsActive)
        {
            throw new InvalidOperationException("An activated attendance policy version is immutable.");
        }

        if (string.IsNullOrWhiteSpace(activatedBy))
        {
            throw new ArgumentException("An activating actor is required.", nameof(activatedBy));
        }

        IsActive = true;
        ActivatedAtUtc = activatedAtUtc.ToUniversalTime();
        ActivatedBy = activatedBy.Trim();
    }

    public void Deactivate()
    {
        IsActive = false;
    }
}
