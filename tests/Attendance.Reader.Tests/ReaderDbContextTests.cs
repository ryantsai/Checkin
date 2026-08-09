using Attendance.Reader.Worker.Persistence;
using Microsoft.EntityFrameworkCore;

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
}
