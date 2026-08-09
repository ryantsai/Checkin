namespace Attendance.Domain.Cards;

public sealed class CardAssignment
{
    private CardAssignment()
    {
    }

    private CardAssignment(
        Guid id,
        string cardIdentifier,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset effectiveFromUtc,
        DateTimeOffset? effectiveToUtc,
        string assignedBy,
        DateTimeOffset createdAtUtc)
    {
        Id = id;
        CardIdentifier = global::Attendance.Domain.Cards.CardIdentifier.Normalize(cardIdentifier);
        EmployeeId = employeeId;
        SiteId = siteId;
        EffectiveFromUtc = effectiveFromUtc.ToUniversalTime();
        EffectiveToUtc = effectiveToUtc?.ToUniversalTime();
        AssignedBy = Require(assignedBy, nameof(assignedBy), 256);
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        ValidateRange(EffectiveFromUtc, EffectiveToUtc);
    }

    public Guid Id { get; private set; }

    public string CardIdentifier { get; private set; } = string.Empty;

    public Guid EmployeeId { get; private set; }

    public Guid SiteId { get; private set; }

    public DateTimeOffset EffectiveFromUtc { get; private set; }

    public DateTimeOffset? EffectiveToUtc { get; private set; }

    public string AssignedBy { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public static CardAssignment Assign(
        Guid id,
        string cardIdentifier,
        Guid employeeId,
        Guid siteId,
        DateTimeOffset effectiveFromUtc,
        string assignedBy,
        DateTimeOffset createdAtUtc,
        DateTimeOffset? effectiveToUtc = null)
    {
        if (id == Guid.Empty || employeeId == Guid.Empty || siteId == Guid.Empty)
        {
            throw new ArgumentException("Assignment, employee, and site identifiers are required.");
        }

        return new CardAssignment(
            id,
            cardIdentifier,
            employeeId,
            siteId,
            effectiveFromUtc,
            effectiveToUtc,
            assignedBy,
            createdAtUtc);
    }

    public bool IsEffectiveAt(DateTimeOffset instantUtc)
    {
        var instant = instantUtc.ToUniversalTime();
        return EffectiveFromUtc <= instant && (EffectiveToUtc is null || instant < EffectiveToUtc.Value);
    }

    public void EndAt(DateTimeOffset effectiveToUtc)
    {
        var end = effectiveToUtc.ToUniversalTime();
        ValidateRange(EffectiveFromUtc, end);
        EffectiveToUtc = end;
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

    private static void ValidateRange(DateTimeOffset from, DateTimeOffset? to)
    {
        if (to is not null && to <= from)
        {
            throw new ArgumentException("Effective end must be after effective start.");
        }
    }
}
