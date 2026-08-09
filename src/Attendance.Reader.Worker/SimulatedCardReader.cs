using System.Threading.Channels;
using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker.Configuration;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Worker;

/// <summary>Deterministic reader used by development and automated tests.</summary>
public sealed class SimulatedCardReader : ICardReader
{
    private readonly Channel<CardObservation> observations;
    private readonly TimeProvider timeProvider;

    public SimulatedCardReader(IOptions<CardReaderOptions> options, TimeProvider? timeProvider = null)
    {
        var capacity = Math.Clamp(options.Value.TestQueueCapacity, 1, 10_000);
        observations = Channel.CreateBounded<CardObservation>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
        this.timeProvider = timeProvider ?? TimeProvider.System;
    }

    public string Name => "Simulated test reader";

    public ReaderConnectionState ConnectionState => ReaderConnectionState.Connected;

    public ValueTask SimulateCardAsync(
        string cardIdentifier,
        DateTimeOffset? observedAt = null,
        string? readerName = null,
        CardTechnology technology = CardTechnology.Contactless,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(cardIdentifier))
        {
            throw new ArgumentException("A card identifier is required.", nameof(cardIdentifier));
        }

        return observations.Writer.WriteAsync(
            new CardObservation(
                cardIdentifier.Trim(),
                string.IsNullOrWhiteSpace(readerName) ? Name : readerName.Trim(),
                observedAt ?? timeProvider.GetUtcNow(),
                technology),
            cancellationToken);
    }

    public IAsyncEnumerable<CardObservation> WatchAsync(CancellationToken cancellationToken) =>
        observations.Reader.ReadAllAsync(cancellationToken);
}
