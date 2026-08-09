using Attendance.Domain.Adjustments;
using Attendance.Domain.ScanEvents;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Persistence;

public sealed class AttendanceDbContext(DbContextOptions<AttendanceDbContext> options)
    : DbContext(options)
{
    public DbSet<RawScanEvent> RawScanEvents => Set<RawScanEvent>();

    public DbSet<AttendanceAdjustment> AttendanceAdjustments => Set<AttendanceAdjustment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("attendance");

        modelBuilder.Entity<RawScanEvent>(entity =>
        {
            entity.ToTable("RawScanEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CardIdentifier).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => new { x.TerminalId, x.TerminalSequence }).IsUnique();
            entity.HasIndex(x => new { x.SiteId, x.OccurredAt });
        });

        modelBuilder.Entity<AttendanceAdjustment>(entity =>
        {
            entity.ToTable("AttendanceAdjustments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AdjustmentType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.CreatedBy).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.TargetId);
        });
    }
}
