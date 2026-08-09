using Attendance.Contracts.Synchronization;
using Attendance.Reader.Worker.Configuration;
using Attendance.Reader.Worker.Persistence;
using Attendance.Reader.Worker.Synchronization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Attendance.Reader.Tests;

public sealed class ReaderRosterTests
{
    [Fact]
    public async Task Card_lookup_honors_effective_window_at_reader_time()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var dbOptions = new DbContextOptionsBuilder<ReaderDbContext>().UseSqlite(connection).Options;
        await using (var setup = new ReaderDbContext(dbOptions))
        {
            await setup.Database.MigrateAsync();
        }

        var now = new DateTimeOffset(2026, 8, 9, 12, 0, 0, TimeSpan.Zero);
        var identity = Options.Create(new ReaderIdentityOptions
        {
            TerminalId = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            SiteId = Guid.Parse("22222222-2222-2222-2222-222222222222")
        });
        var response = new RosterSyncResponse(
            1,
            identity.Value.TerminalId,
            identity.Value.SiteId,
            "cursor-1",
            true,
            now,
            [
                new RosterAssignmentDto(
                    Guid.Parse("33333333-3333-3333-3333-333333333333"),
                    Guid.Parse("44444444-4444-4444-4444-444444444444"),
                    "ABCD-01",
                    "Active Employee",
                    true,
                    now.AddMinutes(-1),
                    now.AddMinutes(1)),
                new RosterAssignmentDto(
                    Guid.Parse("55555555-5555-5555-5555-555555555555"),
                    Guid.Parse("66666666-6666-6666-6666-666666666666"),
                    "FUTURE-01",
                    "Future Employee",
                    true,
                    now.AddMinutes(1),
                    null),
                new RosterAssignmentDto(
                    Guid.Parse("77777777-7777-7777-7777-777777777777"),
                    Guid.Parse("88888888-8888-8888-8888-888888888888"),
                    "EXPIRED-01",
                    "Expired Employee",
                    true,
                    now.AddHours(-2),
                    now.AddMinutes(-1))
            ],
            [],
            now.AddHours(1));

        var repository = new ReaderRosterRepository(
            new TestFactory(dbOptions),
            identity,
            new FixedTimeProvider(now));
        await repository.ApplyAsync(response);

        Assert.NotNull(await repository.FindByCardAsync("ABCD-01"));
        Assert.Null(await repository.FindByCardAsync("FUTURE-01"));
        Assert.Null(await repository.FindByCardAsync("EXPIRED-01"));
    }

    private sealed class TestFactory(DbContextOptions<ReaderDbContext> options) : IDbContextFactory<ReaderDbContext>
    {
        public ReaderDbContext CreateDbContext() => new(options);

        public Task<ReaderDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new ReaderDbContext(options));
    }

    private sealed class FixedTimeProvider(DateTimeOffset value) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => value;
    }
}
