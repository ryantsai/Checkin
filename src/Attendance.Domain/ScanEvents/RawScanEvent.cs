using Attendance.Domain.Cards;

namespace Attendance.Domain.ScanEvents;

public sealed class RawScanEvent
{
    private RawScanEvent()
    {
    }

    private RawScanEvent(
        Guid id,
        Guid siteId,
        Guid terminalId,
        long terminalSequence,
        string cardIdentifier,
        ScanEventType eventType,
        DateTimeOffset occurredAt,
        DateTimeOffset receivedAtUtc)
    {
        Id = id;
        SiteId = siteId;
        TerminalId = terminalId;
        TerminalSequence = terminalSequence;
        CardIdentifier = cardIdentifier;
        EventType = eventType;
        OccurredAt = occurredAt;
        DeviceUtcOffsetMinutes = checked((short)occurredAt.Offset.TotalMinutes);
        ReceivedAtUtc = receivedAtUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public Guid SiteId { get; private set; }

    public Guid TerminalId { get; private set; }

    public long TerminalSequence { get; private set; }

    public string CardIdentifier { get; private set; } = string.Empty;

    public ScanEventType EventType { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public short DeviceUtcOffsetMinutes { get; private set; }

    public DateTimeOffset ReceivedAtUtc { get; private set; }

    public static RawScanEvent Receive(
        Guid id,
        Guid siteId,
        Guid terminalId,
        long terminalSequence,
        string cardIdentifier,
        ScanEventType eventType,
        DateTimeOffset occurredAt,
        DateTimeOffset receivedAtUtc)
    {
        if (id == Guid.Empty || siteId == Guid.Empty || terminalId == Guid.Empty)
        {
            throw new ArgumentException("Event, site, and terminal identifiers are required.");
        }

        if (terminalSequence <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(terminalSequence));
        }

        if (string.IsNullOrWhiteSpace(cardIdentifier))
        {
            throw new ArgumentException("A card identifier is required.", nameof(cardIdentifier));
        }

        if (occurredAt.Offset.TotalMinutes is < -840 or > 840)
        {
            throw new ArgumentOutOfRangeException(nameof(occurredAt), "Device offset must be within the supported UTC range.");
        }

        return new RawScanEvent(
            id,
            siteId,
            terminalId,
            terminalSequence,
            global::Attendance.Domain.Cards.CardIdentifier.Normalize(cardIdentifier),
            eventType,
            occurredAt,
            receivedAtUtc);
    }
}
