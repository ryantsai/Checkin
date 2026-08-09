using Attendance.Contracts.Synchronization;

namespace Attendance.Application.Tests;

public sealed class ManualContractTests
{
    [Fact]
    public void Manual_entry_contract_carries_stable_client_identifier_and_source()
    {
        var id = Guid.NewGuid();
        var request = new ManualAttendanceEntryRequest(
            id,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "CheckOut",
            DateTimeOffset.UtcNow,
            "Missed card tap");

        Assert.Equal(id, request.ManualEntryId);
        Assert.Equal("Manual", request.Source);
    }
}
