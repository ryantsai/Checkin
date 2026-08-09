using Attendance.Application.Attendance;
using Attendance.Domain.Adjustments;
using Attendance.Domain.Auditing;
using Attendance.Infrastructure.SqlServer.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Infrastructure.SqlServer.Services;

public sealed class SqlAttendanceCorrectionService(
    IDbContextFactory<AttendanceDbContext> dbContextFactory,
    TimeProvider timeProvider) : IAttendanceCorrectionService
{
    public async Task<AttendanceCorrectionSummary> AppendAsync(
        Guid adjustmentId,
        string targetType,
        Guid targetId,
        string adjustmentType,
        string reason,
        string actorId,
        string? payloadJson,
        Guid? supersedesAdjustmentId,
        CancellationToken cancellationToken)
    {
        EnsureRequired(adjustmentId, targetId, targetType, adjustmentType, reason, actorId);
        ValidatePayload(payloadJson);
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var existing = await dbContext.AttendanceAdjustments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == adjustmentId, cancellationToken);
        if (existing is not null)
        {
            return IsSame(existing, targetType, targetId, adjustmentType, reason, actorId, payloadJson, supersedesAdjustmentId)
                ? ToSummary(existing)
                : throw new InvalidOperationException("idempotency_conflict");
        }

        if (supersedesAdjustmentId is not null)
        {
            var superseded = await dbContext.AttendanceAdjustments.AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == supersedesAdjustmentId.Value, cancellationToken);
            if (superseded is null || superseded.TargetId != targetId || !string.Equals(superseded.TargetType, targetType.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidOperationException("superseded_adjustment_not_found");
            }
        }

        var adjustment = AttendanceAdjustment.CreateCorrection(
            adjustmentId,
            targetType,
            targetId,
            adjustmentType,
            reason,
            actorId,
            now,
            payloadJson,
            supersedesAdjustmentId);
        dbContext.AttendanceAdjustments.Add(adjustment);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId.Trim(), "attendance-adjustment.appended", nameof(AttendanceAdjustment), adjustment.Id, now, reason.Trim(), payloadJson));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(adjustment);
    }

    public async Task<AttendanceCorrectionSummary> ReverseAsync(
        Guid reversalId,
        Guid adjustmentId,
        string reason,
        string actorId,
        CancellationToken cancellationToken)
    {
        EnsureRequired(reversalId, adjustmentId, "AttendanceProjection", "Reversal", reason, actorId);
        var now = timeProvider.GetUtcNow();
        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var original = await dbContext.AttendanceAdjustments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == adjustmentId, cancellationToken)
            ?? throw new InvalidOperationException("adjustment_not_found");
        var existing = await dbContext.AttendanceAdjustments.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == reversalId, cancellationToken);
        if (existing is not null)
        {
            return existing.ReversesAdjustmentId == adjustmentId &&
                   existing.Reason == reason.Trim() && existing.CreatedBy == actorId.Trim()
                ? ToSummary(existing)
                : throw new InvalidOperationException("idempotency_conflict");
        }

        var reversal = AttendanceAdjustment.CreateReversal(
            reversalId,
            original.TargetType,
            original.TargetId,
            original.Id,
            reason,
            actorId,
            now);
        dbContext.AttendanceAdjustments.Add(reversal);
        dbContext.AuditEntries.Add(AuditEntry.Create(
            Guid.NewGuid(), actorId.Trim(), "attendance-adjustment.reversed", nameof(AttendanceAdjustment), original.Id, now, reason.Trim(),
            $"{{\"reversalId\":\"{reversal.Id:D}\"}}"));
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToSummary(reversal);
    }

    public async Task<IReadOnlyCollection<AttendanceCorrectionSummary>> ListEffectiveAsync(
        string targetType,
        Guid targetId,
        CancellationToken cancellationToken)
    {
        if (targetId == Guid.Empty || string.IsNullOrWhiteSpace(targetType))
        {
            throw new ArgumentException("Target type and identifier are required.");
        }

        await using var dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var adjustments = await dbContext.AttendanceAdjustments.AsNoTracking()
            .Where(x => x.TargetType == targetType.Trim() && x.TargetId == targetId)
            .OrderBy(x => x.CreatedAtUtc)
            .ThenBy(x => x.Id)
            .ToListAsync(cancellationToken);
        var inactive = adjustments
            .Where(x => x.ReversesAdjustmentId is not null || x.SupersedesAdjustmentId is not null)
            .SelectMany(x => new[] { x.ReversesAdjustmentId, x.SupersedesAdjustmentId })
            .Where(x => x is not null)
            .Select(x => x!.Value)
            .ToHashSet();
        return adjustments
            .Where(x => x.ReversesAdjustmentId is null && !inactive.Contains(x.Id))
            .Select(ToSummary)
            .ToArray();
    }

    private static bool IsSame(
        AttendanceAdjustment existing,
        string targetType,
        Guid targetId,
        string adjustmentType,
        string reason,
        string actorId,
        string? payloadJson,
        Guid? supersedesAdjustmentId) =>
        existing.TargetType == targetType.Trim() &&
        existing.TargetId == targetId &&
        existing.AdjustmentType == adjustmentType.Trim() &&
        existing.Reason == reason.Trim() &&
        existing.CreatedBy == actorId.Trim() &&
        existing.PayloadJson == (string.IsNullOrWhiteSpace(payloadJson) ? null : payloadJson.Trim()) &&
        existing.SupersedesAdjustmentId == supersedesAdjustmentId;

    private static void EnsureRequired(Guid adjustmentId, Guid targetId, string targetType, string adjustmentType, string reason, string actorId)
    {
        if (adjustmentId == Guid.Empty || targetId == Guid.Empty)
        {
            throw new ArgumentException("Adjustment and target identifiers are required.");
        }

        if (string.IsNullOrWhiteSpace(targetType) || string.IsNullOrWhiteSpace(adjustmentType) || string.IsNullOrWhiteSpace(reason) || string.IsNullOrWhiteSpace(actorId))
        {
            throw new ArgumentException("Target type, adjustment type, reason, and actor are required.");
        }
    }

    private static void ValidatePayload(string? payloadJson)
    {
        if (payloadJson is null)
        {
            return;
        }

        if (payloadJson.Length > 4000)
        {
            throw new ArgumentOutOfRangeException(nameof(payloadJson), "Payload cannot exceed 4000 characters.");
        }

        try
        {
            using var _ = System.Text.Json.JsonDocument.Parse(payloadJson);
        }
        catch (System.Text.Json.JsonException exception)
        {
            throw new ArgumentException("Payload must be valid JSON.", nameof(payloadJson), exception);
        }
    }

    private static AttendanceCorrectionSummary ToSummary(AttendanceAdjustment adjustment) => new(
        adjustment.Id,
        adjustment.TargetType,
        adjustment.TargetId,
        adjustment.AdjustmentType,
        adjustment.Reason,
        adjustment.CreatedBy,
        adjustment.CreatedAtUtc,
        adjustment.PayloadJson,
        adjustment.ReversesAdjustmentId,
        adjustment.SupersedesAdjustmentId);
}
