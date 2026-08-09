using Attendance.Application.Attendance;
using Attendance.Domain.Attendance;
using Attendance.Domain.Cards;
using Attendance.Domain.People;
using Attendance.Domain.ScanEvents;
using Attendance.Domain.Sites;
using Attendance.Domain.Terminals;
using Attendance.Infrastructure.SqlServer.Persistence;
using Attendance.Infrastructure.SqlServer.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace Attendance.Server.IntegrationTests;

public sealed class CentralCompletionTests
{
    [Fact]
    public async Task Policy_versions_are_activated_once_and_previous_version_is_retired()
    {
        var now = Utc(2026, 8, 10, 8, 0);
        var factory = CreateFactory();
        var site = Site.Create(Guid.NewGuid(), "Policy Site", "UTC", now);
        await using (var context = await factory.CreateDbContextAsync())
        {
            context.Sites.Add(site);
            await context.SaveChangesAsync();
        }

        var service = new SqlAttendancePolicyManagementService(factory, new FixedTimeProvider(now));
        var first = await service.CreateAsync(site.Id, AttendancePolicyMode.AutomaticToggle, TimeSpan.FromSeconds(30), true, "admin", CancellationToken.None);
        var draft = await service.CreateAsync(site.Id, AttendancePolicyMode.ExplicitActions, TimeSpan.Zero, false, "admin", CancellationToken.None);
        Assert.True(first.IsActive);
        Assert.False(draft.IsActive);

        var activated = await service.ActivateAsync(draft.Id, "admin", CancellationToken.None);
        Assert.True(activated.IsActive);
        Assert.Equal("admin", activated.ActivatedBy);

        await using var result = await factory.CreateDbContextAsync();
        Assert.False(await result.AttendancePolicies.Where(x => x.Id == first.Id).Select(x => x.IsActive).SingleAsync());
        Assert.True(await result.AttendancePolicies.Where(x => x.Id == draft.Id).Select(x => x.IsActive).SingleAsync());
    }

    [Fact]
    public async Task Corrections_append_reversal_without_mutating_raw_scan()
    {
        var now = Utc(2026, 8, 10, 8, 0);
        var factory = CreateFactory();
        var site = Site.Create(Guid.NewGuid(), "Correction Site", "UTC", now);
        var terminal = Terminal.Register(Guid.NewGuid(), site.Id, "Kiosk", now);
        var raw = RawScanEvent.Receive(Guid.NewGuid(), site.Id, terminal.Id, 1, "04A1B2C3", ScanEventType.CardPresented, now, now);
        await using (var context = await factory.CreateDbContextAsync())
        {
            context.Sites.Add(site);
            context.Terminals.Add(terminal);
            context.RawScanEvents.Add(raw);
            await context.SaveChangesAsync();
        }

        var service = new SqlAttendanceCorrectionService(factory, new FixedTimeProvider(now));
        var adjustment = await service.AppendAsync(
            Guid.NewGuid(), "RawScanEvent", raw.Id, "MarkInvalid", "Duplicate card presented", "manager", "{\"reason\":\"duplicate\"}", null, CancellationToken.None);
        var reversal = await service.ReverseAsync(Guid.NewGuid(), adjustment.Id, "Review restored event", "manager", CancellationToken.None);
        Assert.Equal(adjustment.Id, reversal.ReversesAdjustmentId);
        Assert.Empty(await service.ListEffectiveAsync("RawScanEvent", raw.Id, CancellationToken.None));

        await using var result = await factory.CreateDbContextAsync();
        Assert.Equal(1, await result.RawScanEvents.CountAsync());
        Assert.Equal(2, await result.AttendanceAdjustments.CountAsync());
    }

    [Fact]
    public async Task Projection_rebuild_replays_stable_input_and_preserves_raw_events()
    {
        var now = Utc(2026, 8, 10, 8, 0);
        var factory = CreateFactory();
        var site = Site.Create(Guid.NewGuid(), "Rebuild Site", "UTC", now);
        var employee = Employee.Create(Guid.NewGuid(), "EMP-1", "Test Employee", now);
        var terminal = Terminal.Register(Guid.NewGuid(), site.Id, "Kiosk", now);
        var assignment = CardAssignment.Assign(Guid.NewGuid(), "04A1B2C3", employee.Id, site.Id, now.AddDays(-1), "admin", now.AddDays(-1));
        var siteAssignment = EmployeeSiteAssignment.Create(Guid.NewGuid(), employee.Id, site.Id, now.AddDays(-1));
        var policy = AttendancePolicy.Create(Guid.NewGuid(), site.Id, 1, AttendancePolicyMode.AutomaticToggle, TimeSpan.Zero, now.AddDays(-1));
        var first = RawScanEvent.Receive(Guid.NewGuid(), site.Id, terminal.Id, 1, "04A1B2C3", ScanEventType.CardPresented, now.AddMinutes(-30), now);
        var second = RawScanEvent.Receive(Guid.NewGuid(), site.Id, terminal.Id, 2, "04A1B2C3", ScanEventType.CardPresented, now.AddMinutes(-10), now);
        await using (var context = await factory.CreateDbContextAsync())
        {
            context.Sites.Add(site);
            context.Employees.Add(employee);
            context.Terminals.Add(terminal);
            context.CardAssignments.Add(assignment);
            context.EmployeeSiteAssignments.Add(siteAssignment);
            context.AttendancePolicies.Add(policy);
            context.RawScanEvents.AddRange(first, second);
            context.AttendanceProjectionWorkItems.Add(AttendanceProjectionWorkItem.Queue(first.Id, now));
            context.AttendanceProjectionWorkItems.Add(AttendanceProjectionWorkItem.Queue(second.Id, now));
            await context.SaveChangesAsync();
        }

        var derivation = new SqlAttendanceDerivationService(factory, new FixedTimeProvider(now));
        var rebuilder = new SqlAttendanceProjectionRebuilder(factory, derivation, new FixedTimeProvider(now));
        var rebuilt = await rebuilder.RebuildAsync(new AttendanceProjectionScope(SiteId: site.Id, EmployeeId: employee.Id), CancellationToken.None);

        Assert.Equal(2, rebuilt.RawEventsReplayed);
        await using var result = await factory.CreateDbContextAsync();
        Assert.Equal(2, await result.RawScanEvents.CountAsync());
        Assert.Equal(1, await result.AttendanceSessions.CountAsync());
        Assert.Equal(2, await result.AttendanceSessionEvents.CountAsync());
    }

    [Fact]
    public void Projection_work_item_uses_retry_backoff_and_lease_expiry()
    {
        var now = Utc(2026, 8, 10, 8, 0);
        var item = AttendanceProjectionWorkItem.Queue(Guid.NewGuid(), now);
        Assert.True(item.TryLease(now, TimeSpan.FromMinutes(1), out var leaseId));
        Assert.Equal(leaseId, item.LeaseId);
        item.MarkFailed("temporary", now, TimeSpan.FromSeconds(4));
        Assert.Equal(AttendanceProjectionWorkStatus.Failed, item.Status);
        Assert.Equal(now.AddSeconds(4), item.NextAttemptAtUtc);
        Assert.False(item.IsReady(now));
        Assert.True(item.IsReady(now.AddSeconds(4)));
    }

    private static IDbContextFactory<AttendanceDbContext> CreateFactory() =>
        new TestDbContextFactory(Guid.NewGuid().ToString("N"));

    private static DateTimeOffset Utc(int year, int month, int day, int hour, int minute) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class TestDbContextFactory(string databaseName) : IDbContextFactory<AttendanceDbContext>
    {
        private readonly DbContextOptions<AttendanceDbContext> options = new DbContextOptionsBuilder<AttendanceDbContext>()
            .UseInMemoryDatabase(databaseName)
            .Options;

        public AttendanceDbContext CreateDbContext() => new(options);

        public Task<AttendanceDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AttendanceDbContext(options));
    }
}
