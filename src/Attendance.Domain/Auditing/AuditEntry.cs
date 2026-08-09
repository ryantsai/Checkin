namespace Attendance.Domain.Auditing;

public sealed class AuditEntry
{
    private AuditEntry()
    {
    }

    private AuditEntry(
        Guid id,
        string actorId,
        string action,
        string entityType,
        Guid entityId,
        string? reason,
        string? dataJson,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        ActorId = Require(actorId, nameof(actorId), 256);
        Action = Require(action, nameof(action), 128);
        EntityType = Require(entityType, nameof(entityType), 128);
        EntityId = entityId;
        Reason = reason?.Trim();
        DataJson = dataJson?.Trim();
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public Guid Id { get; private set; }

    public string ActorId { get; private set; } = string.Empty;

    public string Action { get; private set; } = string.Empty;

    public string EntityType { get; private set; } = string.Empty;

    public Guid EntityId { get; private set; }

    public string? Reason { get; private set; }

    public string? DataJson { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static AuditEntry Create(
        Guid id,
        string actorId,
        string action,
        string entityType,
        Guid entityId,
        DateTimeOffset createdAtUtc,
        string? reason = null,
        string? dataJson = null)
    {
        if (id == Guid.Empty || entityId == Guid.Empty)
        {
            throw new ArgumentException("Audit and entity identifiers are required.");
        }

        return new AuditEntry(id, actorId, action, entityType, entityId, reason, dataJson, createdAtUtc);
    }

    private static string Require(string value, string parameterName, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("A value is required.", parameterName);
        }

        var normalized = value.Trim();
        return normalized.Length > maxLength
            ? throw new ArgumentOutOfRangeException(parameterName, $"Value cannot exceed {maxLength} characters.")
            : normalized;
    }
}
