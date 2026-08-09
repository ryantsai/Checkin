using Attendance.Reader.Worker.Persistence;
using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.LocalApi;
using Attendance.Reader.Worker.Scanning;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Tests;

public sealed class ReaderDbContextTests
{
    [Fact]
    public void Queue_has_terminal_sequence_idempotency_index()
    {
        var options = new DbContextOptionsBuilder<ReaderDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;

        using var dbContext = new ReaderDbContext(options);
        var entity = dbContext.Model.FindEntityType(typeof(QueuedScanEvent));
        Assert.NotNull(entity);

        var index = Assert.Single(
            entity.GetIndexes(),
            candidate => candidate.Properties.Select(property => property.Name)
                .SequenceEqual([nameof(QueuedScanEvent.TerminalId), nameof(QueuedScanEvent.TerminalSequence)]));

        Assert.True(index.IsUnique);
    }

    [Fact]
    public async Task Recorder_commits_sequence_and_event_atomically()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ReaderDbContext>().UseSqlite(connection).Options;
        await using (var setup = new ReaderDbContext(options))
        {
            await setup.Database.MigrateAsync();
        }

        var factory = new TestDbContextFactory(options);
        var publisher = new RecordingPublisher();
        var identity = Options.Create(new ReaderIdentityOptions
        {
            TerminalId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            SiteId = Guid.Parse("22222222-2222-2222-2222-222222222222")
        });
        var cardOptions = Options.Create(new CardReaderOptions { Mode = "Test", DuplicateObservationWindow = TimeSpan.FromSeconds(2) });
        var recorder = new ScanRecorder(factory, identity, cardOptions, publisher, NullLogger<ScanRecorder>.Instance);

        var first = await recorder.RecordObservationAsync(new CardObservation(" 04ab ", "test", DateTimeOffset.UtcNow));
        var duplicate = await recorder.RecordObservationAsync(new CardObservation("04AB", "test", DateTimeOffset.UtcNow.AddMilliseconds(100)));

        Assert.True(first.IsStoredLocally);
        Assert.Equal(1, first.TerminalSequence);
        Assert.True(duplicate.IsDuplicate);
        Assert.Single(publisher.Messages);
        await using var verify = new ReaderDbContext(options);
        Assert.Equal(1, await verify.QueuedScanEvents.CountAsync());
        Assert.Equal(2, await verify.TerminalSequenceStates.Select(state => state.NextSequence).SingleAsync());
    }

    [Fact]
    public async Task Queue_leases_ordered_events_and_applies_terminal_outcome()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ReaderDbContext>().UseSqlite(connection).Options;
        await using (var setup = new ReaderDbContext(options))
        {
            await setup.Database.MigrateAsync();
            setup.QueuedScanEvents.AddRange(
                NewEvent(1),
                NewEvent(2));
            await setup.SaveChangesAsync();
        }

        var repository = new ReaderQueueRepository(new TestDbContextFactory(options));
        var lease = await repository.LeaseScansAsync(Guid.Parse("11111111-1111-1111-1111-111111111111"), 1, TimeSpan.FromMinutes(1));
        Assert.NotNull(lease);
        Assert.Equal(1, lease.Events[0].TerminalSequence);
        await repository.ApplyScanOutcomesAsync(lease.LeaseId, [new(lease.Events[0].Id, Attendance.Contracts.Synchronization.ScanEventSyncOutcome.Accepted, null)]);
        await using var verify = new ReaderDbContext(options);
        Assert.Equal(QueuedScanStatus.Accepted, await verify.QueuedScanEvents.Where(item => item.Id == lease.Events[0].Id).Select(item => item.SyncStatus).SingleAsync());
        Assert.Equal(1, await verify.QueuedScanEvents.CountAsync(item => item.SyncStatus == QueuedScanStatus.Pending));
    }

    [Fact]
    public async Task Upgrade_migration_preserves_pending_scan_rows()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<ReaderDbContext>().UseSqlite(connection).Options;
        await using (var initial = new ReaderDbContext(options))
        {
            var migrator = initial.GetService<IMigrator>();
            await migrator.MigrateAsync("20260809141329_InitialReaderSchema");
            var eventId = Guid.NewGuid();
            var siteId = "22222222-2222-2222-2222-222222222222";
            var terminalId = "11111111-1111-1111-1111-111111111111";
            var card = "AB9";
            var occurredAt = "2026-08-09T00:00:00+00:00";
            var status = "Pending";
            await initial.Database.ExecuteSqlInterpolatedAsync($"INSERT INTO QueuedScanEvents (Id, SiteId, TerminalId, TerminalSequence, CardIdentifier, OccurredAt, SyncStatus, AttemptCount, LastAttemptAtUtc, ServerReasonCode) VALUES ({eventId}, {siteId}, {terminalId}, 9, {card}, {occurredAt}, {status}, 0, NULL, NULL)");
            await migrator.MigrateAsync();
        }

        await using var verify = new ReaderDbContext(options);
        var pending = await verify.QueuedScanEvents.SingleAsync();
        Assert.Equal(9, pending.TerminalSequence);
        Assert.Equal(QueuedScanStatus.Pending, pending.SyncStatus);
        Assert.Equal("CardPresented", pending.EventType);
    }

    private static QueuedScanEvent NewEvent(long sequence) => new()
    {
        Id = Guid.NewGuid(),
        SiteId = Guid.Parse("22222222-2222-2222-2222-222222222222"),
        TerminalId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        TerminalSequence = sequence,
        CardIdentifier = $"AB{sequence}",
        EventType = "CardPresented",
        OccurredAt = DateTimeOffset.UtcNow,
        DeviceUtcOffsetMinutes = 0,
        ReaderName = "test",
        CardTechnology = "Contactless",
        NextAttemptAtUtc = DateTimeOffset.UtcNow
    };

    private sealed class TestDbContextFactory(DbContextOptions<ReaderDbContext> options) : IDbContextFactory<ReaderDbContext>
    {
        public ReaderDbContext CreateDbContext() => new(options);
        public Task<ReaderDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) => Task.FromResult(new ReaderDbContext(options));
    }

    private sealed class RecordingPublisher : ILocalCardEventPublisher
    {
        public List<Attendance.Contracts.Reader.CardPresentedMessage> Messages { get; } = [];
        public Task PublishAsync(Attendance.Contracts.Reader.CardPresentedMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}
