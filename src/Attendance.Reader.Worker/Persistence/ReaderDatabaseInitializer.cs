using Microsoft.EntityFrameworkCore;

namespace Attendance.Reader.Worker.Persistence;

internal sealed class ReaderDatabaseInitializer(
    IDbContextFactory<ReaderDbContext> dbContextFactory,
    ILogger<ReaderDatabaseInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        await dbContext.Database.MigrateAsync(cancellationToken);
        logger.LogInformation("Reader database is ready");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
