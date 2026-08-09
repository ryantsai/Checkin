namespace Attendance.Domain.Attendance;

public enum AttendanceProjectionWorkStatus
{
    Pending = 1,
    Completed = 2,
    Failed = 3
}

public sealed class AttendanceProjectionWorkItem
{
    private AttendanceProjectionWorkItem()
    {
    }

    private AttendanceProjectionWorkItem(Guid rawScanEventId, DateTimeOffset queuedAtUtc)
    {
        RawScanEventId = rawScanEventId;
        QueuedAtUtc = queuedAtUtc.ToUniversalTime();
        NextAttemptAtUtc = QueuedAtUtc;
        Status = AttendanceProjectionWorkStatus.Pending;
    }

    public Guid RawScanEventId { get; private set; }

    public AttendanceProjectionWorkStatus Status { get; private set; }

    public int AttemptCount { get; private set; }

    public string? LastErrorCode { get; private set; }

    public DateTimeOffset QueuedAtUtc { get; private set; }

    public DateTimeOffset? ProcessedAtUtc { get; private set; }

    public DateTimeOffset? LastAttemptAtUtc { get; private set; }

    public DateTimeOffset NextAttemptAtUtc { get; private set; }

    public Guid? LeaseId { get; private set; }

    public DateTimeOffset? LeaseExpiresAtUtc { get; private set; }

    public static AttendanceProjectionWorkItem Queue(Guid rawScanEventId, DateTimeOffset queuedAtUtc)
    {
        if (rawScanEventId == Guid.Empty)
        {
            throw new ArgumentException("Raw scan identifier is required.", nameof(rawScanEventId));
        }

        return new AttendanceProjectionWorkItem(rawScanEventId, queuedAtUtc);
    }

    public bool IsReady(DateTimeOffset nowUtc)
    {
        var now = nowUtc.ToUniversalTime();
        return Status != AttendanceProjectionWorkStatus.Completed
            && NextAttemptAtUtc <= now
            && (LeaseId is null || LeaseExpiresAtUtc <= now);
    }

    public bool TryLease(DateTimeOffset leasedAtUtc, TimeSpan leaseDuration, out Guid leaseId)
    {
        var now = leasedAtUtc.ToUniversalTime();
        if (!IsReady(now))
        {
            leaseId = Guid.Empty;
            return false;
        }

        leaseId = Guid.NewGuid();
        LeaseId = leaseId;
        LeaseExpiresAtUtc = now.Add(leaseDuration);
        MarkAttempt(now);
        return true;
    }

    public void MarkAttempt(DateTimeOffset attemptedAtUtc)
    {
        AttemptCount++;
        LastAttemptAtUtc = attemptedAtUtc.ToUniversalTime();
        NextAttemptAtUtc = LastAttemptAtUtc.Value;
        Status = AttendanceProjectionWorkStatus.Pending;
    }

    public void MarkCompleted(DateTimeOffset processedAtUtc)
    {
        Status = AttendanceProjectionWorkStatus.Completed;
        LastErrorCode = null;
        ProcessedAtUtc = processedAtUtc.ToUniversalTime();
        LastAttemptAtUtc = ProcessedAtUtc;
        NextAttemptAtUtc = ProcessedAtUtc.Value;
        LeaseId = null;
        LeaseExpiresAtUtc = null;
    }

    public void MarkFailed(string errorCode, DateTimeOffset attemptedAtUtc)
    {
        MarkFailed(errorCode, attemptedAtUtc, TimeSpan.Zero);
    }

    public void MarkFailed(string errorCode, DateTimeOffset attemptedAtUtc, TimeSpan retryDelay)
    {
        Status = AttendanceProjectionWorkStatus.Failed;
        LastErrorCode = string.IsNullOrWhiteSpace(errorCode) ? "projection_failed" : errorCode.Trim();
        LastAttemptAtUtc = attemptedAtUtc.ToUniversalTime();
        NextAttemptAtUtc = LastAttemptAtUtc.Value.Add(retryDelay < TimeSpan.Zero ? TimeSpan.Zero : retryDelay);
        LeaseId = null;
        LeaseExpiresAtUtc = null;
    }

    public void ReleaseLease(DateTimeOffset releasedAtUtc)
    {
        LeaseId = null;
        LeaseExpiresAtUtc = null;
        NextAttemptAtUtc = releasedAtUtc.ToUniversalTime();
    }
}
