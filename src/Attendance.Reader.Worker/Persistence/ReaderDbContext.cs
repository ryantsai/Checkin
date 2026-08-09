using Microsoft.EntityFrameworkCore;

namespace Attendance.Reader.Worker.Persistence;

public sealed class ReaderDbContext(DbContextOptions<ReaderDbContext> options)
    : DbContext(options)
{
    public DbSet<QueuedScanEvent> QueuedScanEvents => Set<QueuedScanEvent>();
    public DbSet<CachedCardAssignment> CachedCardAssignments => Set<CachedCardAssignment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QueuedScanEvent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CardIdentifier).HasMaxLength(128).IsRequired();
            entity.Property(x => x.SyncStatus).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ServerReasonCode).HasMaxLength(128);
            entity.HasIndex(x => new { x.TerminalId, x.TerminalSequence }).IsUnique();
            entity.HasIndex(x => new { x.SyncStatus, x.OccurredAt });
        });

        modelBuilder.Entity<CachedCardAssignment>(entity =>
        {
            entity.HasKey(x => x.CardIdentifier);
            entity.Property(x => x.CardIdentifier).HasMaxLength(128);
            entity.Property(x => x.DisplayName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.RosterVersion).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => new { x.SiteId, x.IsActive });
        });
    }
}
