using Attendance.Domain.ScanEvents;

namespace Attendance.Domain.Tests;

public sealed class RawScanEventTests
{
    [Fact]
    public void Receive_normalizes_card_identifier_and_preserves_device_offset()
    {
        var occurredAt = new DateTimeOffset(2026, 8, 9, 8, 30, 0, TimeSpan.FromHours(8));

        var scan = RawScanEvent.Receive(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            1,
            " 04a1b2c3 ",
            ScanEventType.CardPresented,
            occurredAt,
            DateTimeOffset.UtcNow);

        Assert.Equal("04A1B2C3", scan.CardIdentifier);
        Assert.Equal(480, scan.DeviceUtcOffsetMinutes);
        Assert.Equal(occurredAt, scan.OccurredAt);
    }

    [Fact]
    public void Receive_rejects_non_positive_terminal_sequence()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => RawScanEvent.Receive(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            0,
            "04A1B2C3",
            ScanEventType.CardPresented,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow));
    }
}
