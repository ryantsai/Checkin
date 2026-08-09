using Attendance.Domain.Attendance;
using Attendance.Domain.Auditing;
using Attendance.Domain.Cards;
using Attendance.Domain.Adjustments;
using Attendance.Domain.People;
using Attendance.Domain.Roster;
using Attendance.Domain.ScanEvents;
using Attendance.Domain.Sites;
using Attendance.Domain.Terminals;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Persistence;

public sealed class AttendanceDbContext(DbContextOptions<AttendanceDbContext> options)
    : DbContext(options)
{
    public DbSet<RawScanEvent> RawScanEvents => Set<RawScanEvent>();

    public DbSet<AttendanceAdjustment> AttendanceAdjustments => Set<AttendanceAdjustment>();

    public DbSet<Employee> Employees => Set<Employee>();

    public DbSet<Site> Sites => Set<Site>();

    public DbSet<EmployeeSiteAssignment> EmployeeSiteAssignments => Set<EmployeeSiteAssignment>();

    public DbSet<CardAssignment> CardAssignments => Set<CardAssignment>();

    public DbSet<Terminal> Terminals => Set<Terminal>();

    public DbSet<TerminalCredential> TerminalCredentials => Set<TerminalCredential>();

    public DbSet<AttendancePolicy> AttendancePolicies => Set<AttendancePolicy>();

    public DbSet<AttendanceSession> AttendanceSessions => Set<AttendanceSession>();

    public DbSet<AttendanceSessionEvent> AttendanceSessionEvents => Set<AttendanceSessionEvent>();

    public DbSet<AttendanceException> AttendanceExceptions => Set<AttendanceException>();

    public DbSet<AttendanceProjectionWorkItem> AttendanceProjectionWorkItems => Set<AttendanceProjectionWorkItem>();

    public DbSet<ManualAttendanceEntry> ManualAttendanceEntries => Set<ManualAttendanceEntry>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();

    public DbSet<RosterChange> RosterChanges => Set<RosterChange>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("attendance");

        modelBuilder.Entity<RawScanEvent>(entity =>
        {
            entity.ToTable("RawScanEvents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CardIdentifier).HasMaxLength(128).IsRequired();
            entity.Property(x => x.EventType).HasConversion<string>().HasMaxLength(64).IsRequired();
            entity.HasIndex(x => new { x.TerminalId, x.TerminalSequence }).IsUnique();
            entity.HasIndex(x => new { x.SiteId, x.OccurredAt });
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Terminal>().WithMany().HasForeignKey(x => x.TerminalId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceAdjustment>(entity =>
        {
            entity.ToTable("AttendanceAdjustments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TargetType).HasMaxLength(128).IsRequired();
            entity.Property(x => x.AdjustmentType).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.CreatedBy).HasMaxLength(256).IsRequired();
            entity.Property(x => x.PayloadJson).HasMaxLength(4000);
            entity.HasIndex(x => x.TargetId);
            entity.HasIndex(x => new { x.TargetType, x.TargetId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<Employee>(entity =>
        {
            entity.ToTable("Employees");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EmployeeNumber).HasMaxLength(64).IsRequired();
            entity.Property(x => x.DisplayName).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => x.EmployeeNumber).IsUnique();
        });

        modelBuilder.Entity<Site>(entity =>
        {
            entity.ToTable("Sites");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.TimeZoneId).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<EmployeeSiteAssignment>(entity =>
        {
            entity.ToTable("EmployeeSiteAssignments");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.EmployeeId, x.SiteId, x.EffectiveFromUtc });
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CardAssignment>(entity =>
        {
            entity.ToTable("CardAssignments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CardIdentifier).HasMaxLength(128).IsRequired();
            entity.Property(x => x.AssignedBy).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => new { x.CardIdentifier, x.EffectiveFromUtc });
            entity.HasIndex(x => new { x.EmployeeId, x.SiteId, x.EffectiveFromUtc });
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Terminal>(entity =>
        {
            entity.ToTable("Terminals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(200).IsRequired();
            entity.Property(x => x.CredentialState).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.SiteId, x.Name }).IsUnique();
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<TerminalCredential>(entity =>
        {
            entity.ToTable("TerminalCredentials");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.CredentialHash).HasMaxLength(256).IsRequired();
            entity.Property(x => x.State).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.HasIndex(x => x.CredentialHash).IsUnique();
            entity.HasOne<Terminal>().WithMany().HasForeignKey(x => x.TerminalId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AttendancePolicy>(entity =>
        {
            entity.ToTable("AttendancePolicies");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Mode).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.ActivatedBy).HasMaxLength(256);
            entity.HasIndex(x => new { x.SiteId, x.Version }).IsUnique();
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceSession>(entity =>
        {
            entity.ToTable("AttendanceSessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ExceptionCode).HasMaxLength(64);
            entity.HasIndex(x => new { x.EmployeeId, x.SiteId, x.StartUtc });
            entity.HasIndex(x => new { x.EmployeeId, x.SiteId, x.Status }).HasFilter("[Status] = 'Open'");
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<AttendancePolicy>().WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceSessionEvent>(entity =>
        {
            entity.ToTable("AttendanceSessionEvents");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.RawScanEventId).IsUnique().HasFilter("[RawScanEventId] IS NOT NULL");
            entity.HasIndex(x => x.ManualEntryId).IsUnique().HasFilter("[ManualEntryId] IS NOT NULL");
            entity.HasOne<AttendanceSession>().WithMany().HasForeignKey(x => x.SessionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<RawScanEvent>().WithMany().HasForeignKey(x => x.RawScanEventId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ManualAttendanceEntry>().WithMany().HasForeignKey(x => x.ManualEntryId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceException>(entity =>
        {
            entity.ToTable("AttendanceExceptions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(1000).IsRequired();
            entity.HasIndex(x => new { x.SiteId, x.IsResolved, x.CreatedAtUtc });
            entity.HasOne<RawScanEvent>().WithMany().HasForeignKey(x => x.RawScanEventId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AttendanceProjectionWorkItem>(entity =>
        {
            entity.ToTable("AttendanceProjectionWorkItems");
            entity.HasKey(x => x.RawScanEventId);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.LastErrorCode).HasMaxLength(128);
            entity.Property(x => x.NextAttemptAtUtc).IsRequired();
            entity.Property(x => x.LeaseId);
            entity.HasIndex(x => new { x.Status, x.QueuedAtUtc });
            entity.HasOne<RawScanEvent>().WithMany().HasForeignKey(x => x.RawScanEventId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ManualAttendanceEntry>(entity =>
        {
            entity.ToTable("ManualAttendanceEntries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Action).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.Source).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.CreatedBy).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => new { x.EmployeeId, x.SiteId, x.OccurredAt });
            entity.HasOne<Employee>().WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<AuditEntry>(entity =>
        {
            entity.ToTable("AuditEntries");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ActorId).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Action).HasMaxLength(128).IsRequired();
            entity.Property(x => x.EntityType).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Reason).HasMaxLength(1000);
            entity.Property(x => x.DataJson).HasMaxLength(4000);
            entity.HasIndex(x => new { x.EntityType, x.EntityId, x.CreatedAtUtc });
        });

        modelBuilder.Entity<RosterChange>(entity =>
        {
            entity.ToTable("RosterChanges");
            entity.HasKey(x => x.Sequence);
            entity.Property(x => x.Kind).HasConversion<string>().HasMaxLength(32).IsRequired();
            entity.HasIndex(x => new { x.SiteId, x.Sequence });
            entity.HasOne<Site>().WithMany().HasForeignKey(x => x.SiteId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<CardAssignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
