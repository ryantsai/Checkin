using Attendance.Contracts.Synchronization;

namespace Attendance.Application.ScanEvents;

public interface IScanEventIngestor
{
    Task<SyncScanEventsResponse> IngestAsync(
        SyncScanEventsRequest request,
        CancellationToken cancellationToken);
}
