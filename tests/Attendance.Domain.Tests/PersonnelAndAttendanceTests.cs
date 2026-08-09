using Attendance.Domain.Attendance;
using Attendance.Domain.Cards;
using Attendance.Domain.People;

namespace Attendance.Domain.Tests;

public sealed class PersonnelAndAttendanceTests
{
    [Fact]
    public void Card_assignment_is_effective_on_start_and_expires_at_end()
    {
        var from = new DateTimeOffset(2026, 8, 9, 0, 0, 0, TimeSpan.Zero);
        var to = from.AddHours(8);
        var assignment = CardAssignment.Assign(
            Guid.NewGuid(), " 04a1b2c3 ", Guid.NewGuid(), Guid.NewGuid(), from, "admin", from, to);

        Assert.True(assignment.IsEffectiveAt(from));
        Assert.False(assignment.IsEffectiveAt(to));
        Assert.Equal("04A1B2C3", assignment.CardIdentifier);
    }

    [Fact]
    public void Manual_entry_keeps_source_and_requires_reason()
    {
        var entry = ManualAttendanceEntry.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            Guid.NewGuid(),
            AttendanceAction.CheckIn,
            DateTimeOffset.UtcNow,
            " Corrected at manager request ",
            "manager-1",
            DateTimeOffset.UtcNow);

        Assert.Equal(AttendanceEntrySource.Manual, entry.Source);
        Assert.Equal("Corrected at manager request", entry.Reason);
        Assert.Throws<ArgumentException>(() => ManualAttendanceEntry.Create(
            Guid.NewGuid(), entry.EmployeeId, entry.SiteId, AttendanceAction.CheckOut,
            entry.OccurredAt, " ", "manager-1", DateTimeOffset.UtcNow));
    }

    [Fact]
    public void Session_completion_is_deterministic_and_rejects_backwards_end()
    {
        var start = DateTimeOffset.UtcNow;
        var session = AttendanceSession.Open(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), start, Guid.NewGuid(), 1, start, "Manual");

        session.Complete(start.AddMinutes(30), start.AddMinutes(31));

        Assert.Equal(AttendanceSessionStatus.Completed, session.Status);
        Assert.Equal(start.AddMinutes(30), session.EndUtc);
        Assert.Throws<ArgumentException>(() => session.Complete(start.AddMinutes(-1), start));
    }
}
