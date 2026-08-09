namespace Attendance.Reader.Worker.Persistence;

public sealed class CachedCardAssignment
{
    public string CardIdentifier { get; set; } = string.Empty;
    public Guid AssignmentId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid SiteId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public string RosterVersion { get; set; } = string.Empty;
    public DateTimeOffset EffectiveFromUtc { get; set; }
    public DateTimeOffset? EffectiveToUtc { get; set; }
}
