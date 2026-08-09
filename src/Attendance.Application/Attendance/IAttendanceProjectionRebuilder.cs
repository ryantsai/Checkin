namespace Attendance.Application.Attendance;

public sealed record AttendanceProjectionScope(
    Guid? EmployeeId = null,
    Guid? SiteId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    Guid? ProjectionKey = null)
{
    public bool IsEmpty => EmployeeId is null && SiteId is null && FromUtc is null && ToUtc is null && ProjectionKey is null;
}

public sealed record AttendanceProjectionRebuildResult(
    int RawEventsReplayed,
    int ManualEntriesReplayed,
    int SessionsRebuilt,
    int ExceptionsRebuilt,
    DateTimeOffset RebuiltAtUtc);

public interface IAttendanceProjectionRebuilder
{
    Task<AttendanceProjectionRebuildResult> RebuildAsync(
        AttendanceProjectionScope scope,
        CancellationToken cancellationToken);
}
