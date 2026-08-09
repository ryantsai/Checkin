namespace Attendance.Reader.Pcsc;

public sealed class PcscReaderOptions
{
    public const string SectionName = "CardReader";

    public string? PreferredReaderName { get; init; }

    public TimeSpan DuplicateObservationWindow { get; init; } = TimeSpan.FromSeconds(2);
}
