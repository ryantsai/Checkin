namespace Attendance.Domain.Adjustments;

public sealed class AttendanceAdjustment
{
    private AttendanceAdjustment()
    {
    }

    public AttendanceAdjustment(
        Guid id,
        Guid targetId,
        string adjustmentType,
        string reason,
        string createdBy,
        DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty || targetId == Guid.Empty)
        {
            throw new ArgumentException("Adjustment and target identifiers are required.");
        }

        Id = id;
        TargetId = targetId;
        AdjustmentType = RequireText(adjustmentType, nameof(adjustmentType));
        Reason = RequireText(reason, nameof(reason));
        CreatedBy = RequireText(createdBy, nameof(createdBy));
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public Guid TargetId { get; private set; }

    public string AdjustmentType { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    private static string RequireText(string value, string parameterName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A value is required.", parameterName)
            : value.Trim();
}
