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
        DateTimeOffset createdAtUtc,
        string targetType = "AttendanceProjection",
        string? payloadJson = null,
        Guid? reversesAdjustmentId = null,
        Guid? supersedesAdjustmentId = null)
    {
        if (id == Guid.Empty || targetId == Guid.Empty)
        {
            throw new ArgumentException("Adjustment and target identifiers are required.");
        }

        if (reversesAdjustmentId == id || supersedesAdjustmentId == id)
        {
            throw new ArgumentException("An adjustment cannot reference itself.");
        }

        Id = id;
        TargetId = targetId;
        AdjustmentType = RequireText(adjustmentType, nameof(adjustmentType));
        Reason = RequireText(reason, nameof(reason));
        CreatedBy = RequireText(createdBy, nameof(createdBy));
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        TargetType = RequireText(targetType, nameof(targetType));
        PayloadJson = string.IsNullOrWhiteSpace(payloadJson) ? null : payloadJson.Trim();
        ReversesAdjustmentId = reversesAdjustmentId;
        SupersedesAdjustmentId = supersedesAdjustmentId;
    }

    public Guid Id { get; private set; }

    public Guid TargetId { get; private set; }

    public string AdjustmentType { get; private set; } = string.Empty;

    public string Reason { get; private set; } = string.Empty;

    public string CreatedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public string TargetType { get; private set; } = "AttendanceProjection";

    public string? PayloadJson { get; private set; }

    public Guid? ReversesAdjustmentId { get; private set; }

    public Guid? SupersedesAdjustmentId { get; private set; }

    public static AttendanceAdjustment CreateCorrection(
        Guid id,
        string targetType,
        Guid targetId,
        string adjustmentType,
        string reason,
        string createdBy,
        DateTimeOffset createdAtUtc,
        string? payloadJson = null,
        Guid? supersedesAdjustmentId = null) =>
        new(id, targetId, adjustmentType, reason, createdBy, createdAtUtc, targetType, payloadJson, null, supersedesAdjustmentId);

    public static AttendanceAdjustment CreateReversal(
        Guid id,
        string targetType,
        Guid targetId,
        Guid reversesAdjustmentId,
        string reason,
        string createdBy,
        DateTimeOffset createdAtUtc) =>
        new(id, targetId, "Reversal", reason, createdBy, createdAtUtc, targetType, null, reversesAdjustmentId, null);

    private static string RequireText(string value, string parameterName) =>
        string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException("A value is required.", parameterName)
            : value.Trim();
}
