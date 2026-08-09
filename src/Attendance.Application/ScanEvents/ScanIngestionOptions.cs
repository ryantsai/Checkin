namespace Attendance.Application.ScanEvents;

public sealed class ScanIngestionOptions
{
    public int SupportedSchemaVersion { get; init; } = 1;

    public int MaxBatchSize { get; init; } = 100;

    public TimeSpan MaximumClockSkew { get; init; } = TimeSpan.FromDays(7);
}
