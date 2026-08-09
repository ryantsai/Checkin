using Attendance.Application.ScanEvents;
using Attendance.Contracts.Synchronization;
using Attendance.Domain.Attendance;
using Attendance.Domain.Cards;
using Attendance.Domain.People;
using Attendance.Domain.Roster;
using Attendance.Domain.ScanEvents;
using Attendance.Domain.Sites;
using Attendance.Domain.Terminals;
using Attendance.Infrastructure.SqlServer.Persistence;
using Attendance.Infrastructure.SqlServer.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Attendance.Server.IntegrationTests;

public sealed class CentralServiceTests
{
    [Fact]
    public async Task Scan_ingestion_is_idempotent_and_conflicts_are_not_overwritten()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, terminal) = await SeedSiteAndTerminalAsync(factory, now);
        var service = CreateIngestor(factory, now);
        var eventId = Guid.NewGuid();
        var occurredAt = now.AddMinutes(-1);
        var firstRequest = new SyncScanEventsRequest(
            1,
            terminal.Id,
            [new ScanEventDto(
                eventId,
                site.Id,
                terminal.Id,
                1,
                "04a1b2c3",
                "CardPresented",
                occurredAt,
                0)]);

        var accepted = await service.IngestAsync(firstRequest, CancellationToken.None);
        Assert.Equal(ScanEventSyncOutcome.Accepted, Assert.Single(accepted.Results).Outcome);

        var duplicate = await service.IngestAsync(firstRequest, CancellationToken.None);
        Assert.Equal(ScanEventSyncOutcome.Duplicate, Assert.Single(duplicate.Results).Outcome);

        var changedEventId = await service.IngestAsync(
            firstRequest with
            {
                Events = [firstRequest.Events.Single() with { CardIdentifier = "04DEADBE" }]
            },
            CancellationToken.None);
        Assert.Equal(ScanEventSyncOutcome.Conflict, Assert.Single(changedEventId.Results).Outcome);

        var changedSequence = await service.IngestAsync(
            firstRequest with
            {
                Events = [firstRequest.Events.Single() with { EventId = Guid.NewGuid(), TerminalSequence = 1 }]
            },
            CancellationToken.None);
        Assert.Equal(ScanEventSyncOutcome.Conflict, Assert.Single(changedSequence.Results).Outcome);

        await using var dbContext = await factory.CreateDbContextAsync();
        Assert.Equal(1, await dbContext.RawScanEvents.CountAsync());
        var stored = await dbContext.RawScanEvents.SingleAsync();
        Assert.Equal("04A1B2C3", stored.CardIdentifier);
    }

    [Fact]
    public async Task Scan_ingestion_rejects_cross_site_and_inactive_terminals()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, terminal) = await SeedSiteAndTerminalAsync(factory, now);
        var otherSite = Site.Create(Guid.NewGuid(), "Other", "UTC", now);
        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            dbContext.Sites.Add(otherSite);
            await dbContext.SaveChangesAsync();
        }

        var service = CreateIngestor(factory, now);
        var crossSite = await service.IngestAsync(
            new SyncScanEventsRequest(
                1,
                terminal.Id,
                [Scan(siteId: otherSite.Id, terminalId: terminal.Id, sequence: 1)]),
            CancellationToken.None);
        var crossSiteResult = Assert.Single(crossSite.Results);
        Assert.Equal(ScanEventSyncOutcome.Rejected, crossSiteResult.Outcome);
        Assert.Equal("site_mismatch", crossSiteResult.ReasonCode);

        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            var tracked = await dbContext.Terminals.SingleAsync(x => x.Id == terminal.Id);
            tracked.SetActive(false, now);
            await dbContext.SaveChangesAsync();
        }

        var inactive = await service.IngestAsync(
            new SyncScanEventsRequest(
                1,
                terminal.Id,
                [Scan(site.Id, terminal.Id, 2)]),
            CancellationToken.None);
        var inactiveResult = Assert.Single(inactive.Results);
        Assert.Equal(ScanEventSyncOutcome.Rejected, inactiveResult.Outcome);
        Assert.Equal("terminal_not_found", inactiveResult.ReasonCode);
    }

    [Fact]
    public async Task Terminal_credentials_are_site_bound_and_revocation_takes_effect()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, terminal) = await SeedSiteAndTerminalAsync(factory, now);
        var secondTerminal = Terminal.Register(Guid.NewGuid(), site.Id, "Kiosk 2", now);
        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            dbContext.Terminals.Add(secondTerminal);
            await dbContext.SaveChangesAsync();
        }

        var management = new SqlTerminalManagementService(factory, new FixedTimeProvider(now));
        var issued = await management.IssueCredentialAsync(terminal.Id, "admin", CancellationToken.None);
        var validator = new SqlTerminalCredentialValidator(factory);

        var valid = await validator.ValidateAsync(terminal.Id, issued.PlaintextCredential, CancellationToken.None);
        Assert.True(valid.IsValid);
        Assert.Equal(site.Id, valid.Terminal!.SiteId);

        var crossTerminal = await validator.ValidateAsync(secondTerminal.Id, issued.PlaintextCredential, CancellationToken.None);
        Assert.False(crossTerminal.IsValid);

        await management.RevokeCredentialAsync(terminal.Id, "admin", CancellationToken.None);
        var revoked = await validator.ValidateAsync(terminal.Id, issued.PlaintextCredential, CancellationToken.None);
        Assert.False(revoked.IsValid);
    }

    [Fact]
    public async Task Manual_entry_id_is_stable_and_payload_or_actor_changes_conflict()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, employee) = await SeedEmployeeAsync(factory, now);
        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            dbContext.EmployeeSiteAssignments.Add(EmployeeSiteAssignment.Create(
                Guid.NewGuid(), employee.Id, site.Id, now.AddDays(-1)));
            await dbContext.SaveChangesAsync();
        }

        var entryId = Guid.NewGuid();
        var request = new ManualAttendanceEntryRequest(
            entryId,
            employee.Id,
            site.Id,
            "CheckIn",
            now.AddMinutes(-5),
            "Manager correction");
        var service = new SqlManualAttendanceEntryService(factory, new FixedTimeProvider(now), null);

        var accepted = await service.RecordAsync(request, "manager-1", CancellationToken.None);
        Assert.True(accepted.Accepted);

        var duplicate = await service.RecordAsync(request, "manager-1", CancellationToken.None);
        Assert.True(duplicate.Duplicate);

        var changedReason = await service.RecordAsync(request with { Reason = "Different reason" }, "manager-1", CancellationToken.None);
        Assert.Equal("idempotency_conflict", changedReason.ReasonCode);

        var changedActor = await service.RecordAsync(request, "manager-2", CancellationToken.None);
        Assert.Equal("idempotency_conflict", changedActor.ReasonCode);

        await using var resultContext = await factory.CreateDbContextAsync();
        Assert.Equal(1, await resultContext.ManualAttendanceEntries.CountAsync());
    }

    [Fact]
    public async Task Card_assignment_service_honors_effective_boundaries_and_rejects_overlap()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, employee) = await SeedEmployeeAsync(factory, now);
        var service = new SqlCardAssignmentService(factory, new FixedTimeProvider(now));
        var first = await service.AssignAsync(
            "04a1b2c3",
            employee.Id,
            site.Id,
            now,
            now.AddHours(1),
            "admin",
            CancellationToken.None);

        Assert.Equal(now, first.EffectiveFromUtc);
        Assert.Equal(now.AddHours(1), first.EffectiveToUtc);

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.AssignAsync(
            "04A1B2C3",
            employee.Id,
            site.Id,
            now.AddMinutes(30),
            now.AddHours(2),
            "admin",
            CancellationToken.None));

        var adjacent = await service.AssignAsync(
            "04A1B2C3",
            employee.Id,
            site.Id,
            now.AddHours(1),
            now.AddHours(2),
            "admin",
            CancellationToken.None);
        Assert.Equal(now.AddHours(1), adjacent.EffectiveFromUtc);
    }

    [Fact]
    public async Task Scan_projection_retry_does_not_duplicate_provenance()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, employee) = await SeedEmployeeAsync(factory, now);
        var cardAssignment = CardAssignment.Assign(
            Guid.NewGuid(),
            "04A1B2C3",
            employee.Id,
            site.Id,
            now.AddDays(-1),
            "admin",
            now.AddDays(-1));
        var policy = AttendancePolicy.Create(
            Guid.NewGuid(),
            site.Id,
            1,
            AttendancePolicyMode.AutomaticToggle,
            TimeSpan.FromSeconds(30),
            now.AddDays(-1));
        var scan = RawScanEvent.Receive(
            Guid.NewGuid(),
            site.Id,
            Guid.NewGuid(),
            1,
            "04A1B2C3",
            ScanEventType.CardPresented,
            now.AddMinutes(-5),
            now);
        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            dbContext.CardAssignments.Add(cardAssignment);
            dbContext.AttendancePolicies.Add(policy);
            dbContext.RawScanEvents.Add(scan);
            dbContext.AttendanceProjectionWorkItems.Add(AttendanceProjectionWorkItem.Queue(scan.Id, now));
            dbContext.EmployeeSiteAssignments.Add(EmployeeSiteAssignment.Create(
                Guid.NewGuid(), employee.Id, site.Id, now.AddDays(-1)));
            var terminal = Terminal.Register(scan.TerminalId, site.Id, "Kiosk", now.AddDays(-1));
            dbContext.Terminals.Add(terminal);
            await dbContext.SaveChangesAsync();
        }

        var service = new SqlAttendanceDerivationService(factory, new FixedTimeProvider(now));
        await service.DeriveFromScanAsync(scan, CancellationToken.None);
        await service.DeriveFromScanAsync(scan, CancellationToken.None);

        await using var resultContext = await factory.CreateDbContextAsync();
        Assert.Equal(1, await resultContext.AttendanceSessions.CountAsync());
        Assert.Equal(1, await resultContext.AttendanceSessionEvents.CountAsync(x => x.RawScanEventId == scan.Id));
        var workItem = await resultContext.AttendanceProjectionWorkItems.SingleAsync(x => x.RawScanEventId == scan.Id);
        Assert.Equal(AttendanceProjectionWorkStatus.Completed, workItem.Status);
    }

    [Fact]
    public async Task Scan_projection_uses_effective_card_range()
    {
        var now = Utc(2026, 8, 9, 8, 0);
        var factory = CreateFactory();
        var (site, employee) = await SeedEmployeeAsync(factory, now);
        var scan = RawScanEvent.Receive(
            Guid.NewGuid(),
            site.Id,
            Guid.NewGuid(),
            1,
            "04A1B2C3",
            ScanEventType.CardPresented,
            now,
            now);
        await using (var dbContext = await factory.CreateDbContextAsync())
        {
            dbContext.EmployeeSiteAssignments.Add(EmployeeSiteAssignment.Create(
                Guid.NewGuid(), employee.Id, site.Id, now.AddDays(-1), now.AddMinutes(-1)));
            dbContext.CardAssignments.Add(CardAssignment.Assign(
                Guid.NewGuid(),
                "04A1B2C3",
                employee.Id,
                site.Id,
                now.AddDays(-1),
                "admin",
                now.AddDays(-1),
                now.AddMinutes(-1)));
            dbContext.AttendancePolicies.Add(AttendancePolicy.Create(
                Guid.NewGuid(), site.Id, 1, AttendancePolicyMode.AutomaticToggle, TimeSpan.FromSeconds(30), now.AddDays(-1)));
            dbContext.RawScanEvents.Add(scan);
            dbContext.AttendanceProjectionWorkItems.Add(AttendanceProjectionWorkItem.Queue(scan.Id, now));
            dbContext.Terminals.Add(Terminal.Register(scan.TerminalId, site.Id, "Kiosk", now.AddDays(-1)));
            await dbContext.SaveChangesAsync();
        }

        var service = new SqlAttendanceDerivationService(factory, new FixedTimeProvider(now));
        await service.DeriveFromScanAsync(scan, CancellationToken.None);

        await using var resultContext = await factory.CreateDbContextAsync();
        var exception = await resultContext.AttendanceExceptions.SingleAsync(x => x.RawScanEventId == scan.Id);
        Assert.Equal("UnknownCard", exception.Code);
        Assert.Empty(await resultContext.AttendanceSessions.ToListAsync());
    }

    private static SqlScanEventIngestor CreateIngestor(
        IDbContextFactory<AttendanceDbContext> factory,
        DateTimeOffset now) =>
        new(
            factory,
            new FixedTimeProvider(now),
            new ScanIngestionOptions
            {
                SupportedSchemaVersion = 1,
                MaxBatchSize = 100,
                MaximumClockSkew = TimeSpan.FromDays(1)
            },
            null,
            NullLogger<SqlScanEventIngestor>.Instance);

    private static async Task<(Site Site, Terminal Terminal)> SeedSiteAndTerminalAsync(
        IDbContextFactory<AttendanceDbContext> factory,
        DateTimeOffset now)
    {
        var site = Site.Create(Guid.NewGuid(), "Main", "UTC", now);
        var terminal = Terminal.Register(Guid.NewGuid(), site.Id, "Kiosk", now);
        await using var dbContext = await factory.CreateDbContextAsync();
        dbContext.Sites.Add(site);
        dbContext.Terminals.Add(terminal);
        await dbContext.SaveChangesAsync();
        return (site, terminal);
    }

    private static async Task<(Site Site, Employee Employee)> SeedEmployeeAsync(
        IDbContextFactory<AttendanceDbContext> factory,
        DateTimeOffset now)
    {
        var site = Site.Create(Guid.NewGuid(), "Main", "UTC", now);
        var employee = Employee.Create(Guid.NewGuid(), $"EMP-{Guid.NewGuid():N}"[..12], "Test Employee", now);
        await using var dbContext = await factory.CreateDbContextAsync();
        dbContext.Sites.Add(site);
        dbContext.Employees.Add(employee);
        await dbContext.SaveChangesAsync();
        return (site, employee);
    }

    private static ScanEventDto Scan(Guid siteId, Guid terminalId, long sequence) => new(
        Guid.NewGuid(),
        siteId,
        terminalId,
        sequence,
        "04A1B2C3",
        "CardPresented",
        Utc(2026, 8, 9, 7, 59),
        0);

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    private static IDbContextFactory<AttendanceDbContext> CreateFactory() =>
        new TestDbContextFactory(Guid.NewGuid().ToString("N"));

    private sealed class TestDbContextFactory(string databaseName) : IDbContextFactory<AttendanceDbContext>
    {
        private readonly DbContextOptions<AttendanceDbContext> options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        public AttendanceDbContext CreateDbContext() => new(options);

        public Task<AttendanceDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AttendanceDbContext(options));
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
