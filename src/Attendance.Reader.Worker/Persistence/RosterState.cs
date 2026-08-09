namespace Attendance.Reader.Worker.Persistence;

public sealed class RosterState
{
    public int Id { get; set; }
    public Guid SiteId { get; set; }
    public string Cursor { get; set; } = string.Empty;
    public string RosterVersion { get; set; } = string.Empty;
    public DateTimeOffset? GeneratedAtUtc { get; set; }
    public DateTimeOffset? LastRefreshAtUtc { get; set; }
    public DateTimeOffset? ExpiresAtUtc { get; set; }
}
