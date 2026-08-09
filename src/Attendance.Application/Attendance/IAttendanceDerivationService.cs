using Attendance.Domain.ScanEvents;

namespace Attendance.Application.Attendance;

public interface IAttendanceDerivationService
{
    Task DeriveFromScanAsync(RawScanEvent scanEvent, CancellationToken cancellationToken);

    Task DeriveFromManualAsync(Guid manualEntryId, CancellationToken cancellationToken);
}

public interface IAttendanceProjectionReconciler
{
    Task<int> ProcessPendingAsync(int limit, CancellationToken cancellationToken);
}

public sealed class AttendanceProjectionWorkerOptions
{
    public TimeSpan PollInterval { get; init; } = TimeSpan.FromSeconds(5);

    public int BatchSize { get; init; } = 25;

    public TimeSpan LeaseDuration { get; init; } = TimeSpan.FromMinutes(2);

    public TimeSpan MaximumRetryDelay { get; init; } = TimeSpan.FromMinutes(5);
}
