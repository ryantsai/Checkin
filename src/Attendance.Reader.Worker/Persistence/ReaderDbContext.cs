using Microsoft.EntityFrameworkCore;

namespace Attendance.Reader.Worker.Persistence;

public sealed class ReaderDbContext(DbContextOptions<ReaderDbContext> options)
    : DbContext(options)
{
    public DbSet<QueuedScanEvent> QueuedScanEvents => Set<QueuedScanEvent>();
    public DbSet<QueuedManualAttendance> QueuedManualAttendances => Set<QueuedManualAttendance>();
    public DbSet<CachedCardAssignment> CachedCardAssignments => Set<CachedCardAssignment>();
    public DbSet<TerminalSequenceState> TerminalSequenceStates => Set<TerminalSequenceState>();
    public DbSet<RosterState> RosterStates => Set<RosterState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<QueuedScanEvent>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CardIdentifier).HasMaxLength(128).IsRequired();
            entity.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.ReaderName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.CardTechnology).HasMaxLength(32).IsRequired();
            entity.Property(x => x.SyncStatus)
                .HasConversion<string>()
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(x => x.ServerReasonCode).HasMaxLength(128);
            entity.HasIndex(x => new { x.TerminalId, x.TerminalSequence }).IsUnique();
            entity.HasIndex(x => new { x.SyncStatus, x.OccurredAt });
            entity.HasIndex(x => new { x.SyncStatus, x.NextAttemptAtUtc, x.TerminalSequence });
            entity.HasIndex(x => x.LeaseExpiresAtUtc);
        });

        modelBuilder.Entity<QueuedManualAttendance>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(512).IsRequired();
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.Property(x => x.SyncStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.ServerReasonCode).HasMaxLength(128);
            entity.HasIndex(x => new { x.SyncStatus, x.NextAttemptAtUtc, x.OccurredAt });
            entity.HasIndex(x => x.LeaseExpiresAtUtc);
        });

        modelBuilder.Entity<CachedCardAssignment>(entity =>
        {
            entity.HasKey(x => x.CardIdentifier);
            entity.Property(x => x.AssignmentId).IsRequired();
            entity.Property(x => x.CardIdentifier).HasMaxLength(128);
            entity.Property(x => x.DisplayName).HasMaxLength(256).IsRequired();
            entity.Property(x => x.RosterVersion).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => new { x.SiteId, x.IsActive });
            entity.HasIndex(x => x.AssignmentId);
        });

        modelBuilder.Entity<TerminalSequenceState>(entity =>
        {
            entity.HasKey(x => x.TerminalId);
            entity.Property(x => x.NextSequence).IsRequired();
        });

        modelBuilder.Entity<RosterState>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Cursor).HasMaxLength(256).IsRequired();
            entity.Property(x => x.RosterVersion).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.SiteId).IsUnique();
        });
    }
}
