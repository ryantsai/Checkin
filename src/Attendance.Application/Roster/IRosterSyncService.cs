using Attendance.Contracts.Synchronization;

namespace Attendance.Application.Roster;

public interface IRosterSyncService
{
    Task<RosterSyncResponse> GetAsync(
        Guid terminalId,
        string? cursor,
        CancellationToken cancellationToken);
}
