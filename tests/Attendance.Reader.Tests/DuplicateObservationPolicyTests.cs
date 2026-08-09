using Attendance.Reader.Abstractions;
using Attendance.Reader.Worker.Scanning;

namespace Attendance.Reader.Tests;

public sealed class DuplicateObservationPolicyTests
{
    [Fact]
    public void Failed_commit_can_be_retried_without_suppression()
    {
        var policy = new DuplicateObservationPolicy(TimeProvider.System, TimeSpan.FromSeconds(2));
        var observation = new CardObservation("ABCD", "reader", DateTimeOffset.UtcNow);

        Assert.False(policy.IsDuplicate(observation));
        // The recorder intentionally calls Record only after SQLite commit.
        Assert.False(policy.IsDuplicate(observation));
        policy.Record(observation);
        Assert.True(policy.IsDuplicate(observation));
    }
}
