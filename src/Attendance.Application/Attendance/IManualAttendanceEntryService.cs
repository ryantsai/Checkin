using Attendance.Contracts.Synchronization;

namespace Attendance.Application.Attendance;

public interface IManualAttendanceEntryService
{
    Task<ManualAttendanceEntryResponse> RecordAsync(
        ManualAttendanceEntryRequest request,
        string actorId,
        CancellationToken cancellationToken);
}
