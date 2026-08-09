namespace Attendance.Application.Attendance;

public sealed record AttendanceCorrectionSummary(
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

public interface IAttendanceCorrectionService
{
    Task<AttendanceCorrectionSummary> AppendAsync(
        Guid adjustmentId,
        string targetType,
        Guid targetId,
        string adjustmentType,
        string reason,
        string actorId,
        string? payloadJson,
        Guid? supersedesAdjustmentId,
        CancellationToken cancellationToken);

    Task<AttendanceCorrectionSummary> ReverseAsync(
        Guid reversalId,
        Guid adjustmentId,
        string reason,
        string actorId,
        CancellationToken cancellationToken);

    Task<IReadOnlyCollection<AttendanceCorrectionSummary>> ListEffectiveAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken);
}
