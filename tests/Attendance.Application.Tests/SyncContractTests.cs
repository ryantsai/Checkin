using Attendance.Contracts.Synchronization;

namespace Attendance.Application.Tests;

public sealed class SyncContractTests
{
    [Fact]
    public void Accepted_outcome_has_stable_wire_value()
    {
        Assert.Equal(1, (int)ScanEventSyncOutcome.Accepted);
    }
}
