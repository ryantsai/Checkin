namespace Attendance.Contracts.Synchronization;

public sealed record AttendanceCorrectionRequest(
    Guid AdjustmentId,
    string TargetType,
    Guid TargetId,
    string AdjustmentType,
    string Reason,
    string? PayloadJson = null,
    Guid? SupersedesAdjustmentId = null);

public sealed record AttendanceReversalRequest(
    Guid ReversalId,
    Guid AdjustmentId,
    string Reason);

public sealed record AttendanceCorrectionResponse(
    Guid Id,
    string TargetType,
    Guid TargetId,
    string AdjustmentType,
    string Reason,
    string CreatedBy,
    DateTimeOffset CreatedAtUtc,
    string? PayloadJson,
    Guid? ReversesAdjustmentId,
    Guid? SupersedesAdjustmentId);
